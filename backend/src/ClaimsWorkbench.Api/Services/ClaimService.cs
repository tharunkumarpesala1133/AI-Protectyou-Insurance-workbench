using ClaimsWorkbench.Api.Contracts;
using ClaimsWorkbench.Api.Data;
using ClaimsWorkbench.Api.Domain;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;

namespace ClaimsWorkbench.Api.Services;

public class ClaimService(WorkbenchDb db, IDocumentStore store, TimeProvider clock)
{
    public const long MaxDocumentBytes = 10 * 1024 * 1024;
    public const int MaxCommentLength = 2000;
    private static readonly Regex EmailPattern = new(
        @"^[A-Z0-9_%+-]+(?:\.[A-Z0-9_%+-]+)*@(?:[A-Z0-9](?:[A-Z0-9-]{0,61}[A-Z0-9])?\.)+[A-Z0-9](?:[A-Z0-9-]{0,61}[A-Z0-9])$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly HashSet<string> AllowedExtensions = [".pdf", ".jpg", ".jpeg", ".png", ".docx", ".txt"];
    private static readonly HashSet<string> Categories = ["Photo", "Estimate", "Invoice", "PoliceReport", "Correspondence", "Other"];

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    // ---------------- Queries ----------------

    public async Task<PagedResult<ClaimSummaryDto>> ListAsync(ClaimQuery q, CancellationToken ct)
    {
        var page = Math.Max(q.Page, 1);
        var size = Math.Clamp(q.PageSize, 1, 100);
        var now = Now;

        var query = db.Claims.AsNoTracking().AsQueryable();
        if (q.Status is { } s) query = query.Where(c => c.Status == s);
        if (q.AdjusterId is { } a) query = query.Where(c => c.AdjusterId == a);
        if (q.Type is { } t) query = query.Where(c => c.Type == t);
        if (q.Priority is { } p) query = query.Where(c => c.Priority == p);
        if (q.Overdue == true) query = query.Where(ClaimWorkflow.OverdueExpr(now));
        if (!string.IsNullOrWhiteSpace(q.Q))
        {
            var term = q.Q.Trim();
            query = query.Where(c => EF.Functions.Like(c.ClaimNumber, $"%{term}%")
                                     || EF.Functions.Like(c.Claimant.FullName, $"%{term}%")
                                     || EF.Functions.Like(c.Policy.PolicyNumber, $"%{term}%"));
        }

        // Money columns are TEXT in SQLite, so sorting is limited to non-money fields (see ADR-003).
        query = q.Sort switch
        {
            "oldest" => query.OrderBy(c => c.ReportedDate),
            "updated" => query.OrderByDescending(c => c.UpdatedAt),
            "priority" => query.OrderByDescending(c => c.Priority == Priority.High ? 3 : c.Priority == Priority.Medium ? 2 : 1)
                               .ThenBy(c => c.ReportedDate),
            _ => query.OrderByDescending(c => c.ReportedDate),
        };

        var total = await query.CountAsync(ct);
        var rows = await query.Skip((page - 1) * size).Take(size)
            .Include(c => c.Claimant).Include(c => c.Policy).Include(c => c.Adjuster)
            .ToListAsync(ct);
        return new PagedResult<ClaimSummaryDto>(rows.Select(c => ToSummary(c, now)).ToList(), total, page, size);
    }

    public async Task<ClaimDetailDto> GetAsync(int id, CancellationToken ct) =>
        ToDetail(await LoadAsync(id, tracking: false, ct), Now);

    public async Task<ClaimDetailDto> CreateFnolAsync(CreateFnolRequest request, string actor, CancellationToken ct)
    {
        if (request.PolicyId <= 0)
            throw new RuleViolationException("Select a policy.");
        if (string.IsNullOrWhiteSpace(request.ClaimantName) || request.ClaimantName.Length > 150)
            throw new RuleViolationException("Claimant name is required and must be 150 characters or fewer.");
        var email = request.ClaimantEmail?.Trim() ?? "";
        var atIndex = email.IndexOf('@');
        if (email.Length > 254 || atIndex > 64 || !EmailPattern.IsMatch(email))
            throw new RuleViolationException("A valid claimant email is required.");
        if (string.IsNullOrWhiteSpace(request.ClaimantPhone) || request.ClaimantPhone.Length > 40)
            throw new RuleViolationException("Claimant phone is required and must be 40 characters or fewer.");
        if (string.IsNullOrWhiteSpace(request.Description) || request.Description.Length > 2000)
            throw new RuleViolationException("Incident details are required and must be 2000 characters or fewer.");

        var policy = await db.Policies.FirstOrDefaultAsync(p => p.Id == request.PolicyId, ct)
                     ?? throw new NotFoundException($"Policy {request.PolicyId} not found.");
        var lossDate = DateTime.SpecifyKind(request.LossDate.Date, DateTimeKind.Utc);
        var now = Now;
        if (lossDate > now.Date)
            throw new RuleViolationException("Loss date cannot be in the future.");
        if (lossDate < policy.StartDate.Date || lossDate > policy.EndDate.Date)
            throw new RuleViolationException("Loss date is outside the policy period.");

        var claim = new Claim
        {
            ClaimNumber = $"FNOL-{now:yyyy}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}",
            Type = policy.CoverType,
            Status = ClaimStatus.New,
            Priority = Priority.Medium,
            Description = request.Description.Trim(),
            LossDate = lossDate,
            ReportedDate = now,
            UpdatedAt = now,
            Claimant = new Claimant
            {
                FullName = request.ClaimantName.Trim(),
                Email = email,
                Phone = request.ClaimantPhone.Trim(),
            },
            Policy = policy,
            Reserve = 0,
            Paid = 0,
            Events =
            [
                new ClaimEvent
                {
                    Type = ClaimEventType.Created,
                    Summary = "First notice of loss received",
                    Actor = actor,
                    OccurredAt = now,
                },
            ],
        };

        db.Claims.Add(claim);
        await db.SaveChangesAsync(ct);
        return await GetAsync(claim.Id, ct);
    }

    public async Task<WorkbenchSummaryDto> SummaryAsync(int? adjusterId, CancellationToken ct)
    {
        var now = Now;
        var baseQ = db.Claims.AsNoTracking().AsQueryable();
        if (adjusterId is { } a) baseQ = baseQ.Where(c => c.AdjusterId == a);

        var byStatus = await baseQ.GroupBy(c => c.Status)
            .Select(g => new StatusCount(g.Key, g.Count())).ToListAsync(ct);

        var overdue = await baseQ.CountAsync(ClaimWorkflow.OverdueExpr(now), ct);
        var highOpen = await baseQ.CountAsync(c => c.Priority == Priority.High
            && c.Status != ClaimStatus.Closed && c.Status != ClaimStatus.Rejected, ct);

        // Decimal SUM is not translatable on SQLite; the open set is small, so aggregate in memory.
        var money = await baseQ.Where(c => c.Status != ClaimStatus.Closed && c.Status != ClaimStatus.Rejected)
            .Select(c => new { c.Reserve, c.Paid }).ToListAsync(ct);
        var reserve = money.Sum(m => m.Reserve);
        var paid = money.Sum(m => m.Paid);

        var ordered = Enum.GetValues<ClaimStatus>()
            .Select(s => byStatus.FirstOrDefault(x => x.Status == s) ?? new StatusCount(s, 0)).ToList();
        return new WorkbenchSummaryDto(money.Count, overdue, highOpen, reserve, paid, reserve - paid, ordered, now);
    }

    // ---------------- Commands ----------------

    public async Task<ClaimDetailDto> ChangeStatusAsync(int id, ChangeStatusRequest r, string actor, CancellationToken ct)
    {
        var claim = await LoadAsync(id, true, ct);
        CheckVersion(claim, r.ExpectedVersion);
        ClaimWorkflow.ValidateTransition(claim, r.ToStatus, r.Reason);

        var from = claim.Status;
        claim.Status = r.ToStatus;
        var note = $"Status changed from {DisplayStatus(from)} to {DisplayStatus(r.ToStatus)}";
        if (r.ToStatus == ClaimStatus.Closed && claim.Outstanding > 0)
        {
            // Closing releases the unused reserve so it stops counting as exposure.
            note += $"; released reserve of {claim.Outstanding:N2}";
            claim.Reserve = claim.Paid;
        }
        if (!string.IsNullOrWhiteSpace(r.Reason)) note += $". Reason: {r.Reason.Trim()}";
        Touch(claim, ClaimEventType.StatusChanged, note, actor);
        return await SaveAsync(claim, ct);
    }

    public async Task<ClaimDetailDto> AddCommentAsync(int id, AddCommentRequest r, string actor, CancellationToken ct)
    {
        var claim = await LoadAsync(id, true, ct);
        CheckVersion(claim, r.ExpectedVersion);
        var comment = r.Comment?.Trim() ?? "";
        if (comment.Length == 0 || comment.Length > MaxCommentLength)
            throw new RuleViolationException($"A comment is required and must be {MaxCommentLength} characters or fewer.");

        Touch(claim, ClaimEventType.CommentAdded, $"Internal comment: {comment}", actor);
        return await SaveAsync(claim, ct);
    }

    public async Task<ClaimDetailDto> SetReserveAsync(int id, SetReserveRequest r, string actor, CancellationToken ct)
    {
        var claim = await LoadAsync(id, true, ct);
        CheckVersion(claim, r.ExpectedVersion);
        if (!ClaimWorkflow.IsOpen(claim.Status) || claim.Status == ClaimStatus.Closed)
            throw new RuleViolationException("The reserve of a closed or rejected claim cannot be changed.");
        if (r.Amount < claim.Paid)
            throw new RuleViolationException($"Reserve cannot be lower than the amount already paid ({claim.Paid:N2}).");
        if (r.Amount > claim.Policy.CoverageLimit)
            throw new RuleViolationException($"Reserve exceeds the policy coverage limit ({claim.Policy.CoverageLimit:N2}).");
        if (string.IsNullOrWhiteSpace(r.Reason))
            throw new RuleViolationException("A reason is required when changing the reserve.");

        var old = claim.Reserve;
        claim.Reserve = r.Amount;
        Touch(claim, ClaimEventType.ReserveChanged,
            $"Reserve changed from {old:N2} to {r.Amount:N2}. Reason: {r.Reason.Trim()}", actor);
        return await SaveAsync(claim, ct);
    }

    public async Task<ClaimDetailDto> RecordPaymentAsync(int id, RecordPaymentRequest r, string actor, CancellationToken ct)
    {
        var claim = await LoadAsync(id, true, ct);
        CheckVersion(claim, r.ExpectedVersion);
        if (claim.Status is not (ClaimStatus.Approved or ClaimStatus.Settled))
            throw new RuleViolationException("Payments can only be recorded on approved or settled claims.");
        if (r.Amount <= 0) throw new RuleViolationException("Payment amount must be greater than zero.");
        if (claim.Paid + r.Amount > claim.Reserve)
            throw new RuleViolationException($"Payment exceeds the outstanding reserve ({claim.Outstanding:N2}). Increase the reserve first.");

        claim.Paid += r.Amount;
        var note = $"Payment of {r.Amount:N2} recorded";
        if (!string.IsNullOrWhiteSpace(r.Note)) note += $". {r.Note.Trim()}";
        Touch(claim, ClaimEventType.PaymentRecorded, note, actor);
        return await SaveAsync(claim, ct);
    }

    public async Task<ClaimDetailDto> AssignAsync(int id, AssignRequest r, string actor, CancellationToken ct)
    {
        var claim = await LoadAsync(id, true, ct);
        CheckVersion(claim, r.ExpectedVersion);
        string name = "Unassigned";
        if (r.AdjusterId is { } aid)
        {
            var adj = await db.Adjusters.FindAsync([aid], ct) ?? throw new NotFoundException($"Adjuster {aid} not found.");
            claim.Adjuster = adj; claim.AdjusterId = adj.Id; name = adj.Name;
        }
        else { claim.Adjuster = null; claim.AdjusterId = null; }
        Touch(claim, ClaimEventType.Assigned, $"Assigned to {name}", actor);
        return await SaveAsync(claim, ct);
    }

    public async Task<ClaimDetailDto> AddDocumentAsync(int id, string fileName, string contentType, long length,
        string? category, Stream content, string actor, CancellationToken ct)
    {
        var claim = await LoadAsync(id, true, ct);
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext))
            throw new RuleViolationException($"File type '{ext}' is not allowed. Allowed: {string.Join(", ", AllowedExtensions)}.");
        if (length <= 0) throw new RuleViolationException("The file is empty.");
        if (length > MaxDocumentBytes) throw new RuleViolationException("The file exceeds the 10 MB limit.");
        var cat = Categories.FirstOrDefault(c => c.Equals(category, StringComparison.OrdinalIgnoreCase)) ?? "Other";

        // File first, then the row. If the DB write fails we delete the file so nothing is orphaned.
        var key = await store.SaveAsync(id, content, ext, ct);
        try
        {
            var safeName = Path.GetFileName(fileName);
            claim.Documents.Add(new ClaimDocument
            {
                FileName = safeName, ContentType = contentType, SizeBytes = length, Category = cat,
                StorageKey = key, UploadedBy = actor, UploadedAt = Now,
            });
            // Documents do not change claim data, so the claim version is not bumped.
            claim.Events.Add(NewEvent(ClaimEventType.DocumentAttached, $"Document attached: {safeName} ({cat})", actor));
            claim.UpdatedAt = Now;
            await db.SaveChangesAsync(ct);
        }
        catch { store.Delete(key); throw; }
        return await GetAsync(id, ct);
    }

    public async Task<(Stream Content, ClaimDocument Doc)> OpenDocumentAsync(int claimId, int docId, CancellationToken ct)
    {
        var doc = await db.Documents.AsNoTracking().FirstOrDefaultAsync(d => d.Id == docId && d.ClaimId == claimId, ct)
                  ?? throw new NotFoundException("Document not found.");
        return (store.OpenRead(doc.StorageKey), doc);
    }

    /// <summary>Queues a message in the outbox. Delivery happens asynchronously (see OutboxProcessor).</summary>
    public async Task<ClaimDetailDto> QueueMessageAsync(int id, SendMessageRequest r, string actor, CancellationToken ct)
    {
        var claim = await LoadAsync(id, true, ct);
        if (string.IsNullOrWhiteSpace(r.Body)) throw new RuleViolationException("Message body is required.");
        if (r.Body.Length > 2000) throw new RuleViolationException("Message body is limited to 2000 characters.");
        var repairer = await db.Repairers.FindAsync([r.RepairerId], ct)
                       ?? throw new NotFoundException($"Repairer {r.RepairerId} not found.");

        // Message row and audit event commit together, or not at all.
        claim.Messages.Add(new RepairerMessage
        {
            RepairerId = repairer.Id, Body = r.Body.Trim(), SentBy = actor,
            CreatedAt = Now, NextAttemptAt = Now,
        });
        if (claim.RepairerId is null) { claim.RepairerId = repairer.Id; claim.Repairer = repairer; }
        claim.Events.Add(NewEvent(ClaimEventType.MessageQueued, $"Message queued for {repairer.Name}", actor));
        claim.UpdatedAt = Now;
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    // ---------------- Helpers ----------------

    private async Task<Claim> LoadAsync(int id, bool tracking, CancellationToken ct)
    {
        var q = db.Claims.AsQueryable();
        if (!tracking) q = q.AsNoTracking();
        return await q.Include(c => c.Claimant).Include(c => c.Policy).Include(c => c.Adjuster).Include(c => c.Repairer)
                   .Include(c => c.Events).Include(c => c.Documents).Include(c => c.Messages).ThenInclude(m => m.Repairer)
                   .AsSplitQuery()
                   .FirstOrDefaultAsync(c => c.Id == id, ct)
               ?? throw new NotFoundException($"Claim {id} not found.");
    }

    private static void CheckVersion(Claim claim, int expected)
    {
        if (claim.Version != expected)
            throw new ConflictException(
                $"This claim was changed by someone else (you have version {expected}, current is {claim.Version}). Reload and try again.",
                claim.Version);
    }

    private static string DisplayStatus(ClaimStatus status) =>
        status == ClaimStatus.WaitingForInformation ? "Waiting for Information" : status.ToString();

    private ClaimEvent NewEvent(ClaimEventType type, string summary, string actor) =>
        new() { Type = type, Summary = summary, Actor = actor, OccurredAt = Now };

    /// <summary>Bumps the version, stamps the update time and appends the audit event.</summary>
    private void Touch(Claim claim, ClaimEventType type, string summary, string actor)
    {
        claim.Version++;
        claim.UpdatedAt = Now;
        claim.Events.Add(NewEvent(type, summary, actor));
    }

    private async Task<ClaimDetailDto> SaveAsync(Claim claim, CancellationToken ct)
    {
        try
        {
            // One SaveChanges = one transaction: claim change and audit event are atomic.
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone wrote between our read and write; the Version token caught it.
            var current = await db.Claims.AsNoTracking().Where(c => c.Id == claim.Id).Select(c => c.Version).FirstAsync(ct);
            throw new ConflictException("This claim was changed by someone else. Reload and try again.", current);
        }
        return ToDetail(claim, Now);
    }

    private static ClaimSummaryDto ToSummary(Claim c, DateTime now) => new(
        c.Id, c.ClaimNumber, c.Type, c.Status, c.Priority, c.Claimant.FullName, c.Policy.PolicyNumber,
        c.AdjusterId, c.Adjuster?.Name, c.Reserve, c.Paid, c.Outstanding,
        c.LossDate, c.ReportedDate, c.UpdatedAt, (int)(now - c.ReportedDate).TotalDays,
        ClaimWorkflow.IsOverdue(c, now), c.Version);

    private static ClaimDetailDto ToDetail(Claim c, DateTime now) => new(
        ToSummary(c, now), c.Description,
        new ClaimantDto(c.Claimant.Id, c.Claimant.FullName, c.Claimant.Email, c.Claimant.Phone),
        new PolicyDto(c.Policy.Id, c.Policy.PolicyNumber, c.Policy.Market, c.Policy.CoverType,
            c.Policy.CoverageLimit, c.Policy.Excess, c.Policy.StartDate, c.Policy.EndDate),
        c.Repairer is null ? null : new RepairerDto(c.Repairer.Id, c.Repairer.Name, c.Repairer.Email, c.Repairer.City),
        c.Policy.CoverageLimit - c.Reserve,
        ClaimWorkflow.AllowedFrom(c.Status),
        c.Events.OrderByDescending(e => e.OccurredAt).ThenByDescending(e => e.Id)
            .Select(e => new EventDto(e.Id, e.Type, e.Summary, e.Actor, e.OccurredAt)).ToList(),
        c.Documents.OrderByDescending(d => d.UploadedAt)
            .Select(d => new DocumentDto(d.Id, d.FileName, d.ContentType, d.SizeBytes, d.Category, d.UploadedBy, d.UploadedAt)).ToList(),
        c.Messages.OrderByDescending(m => m.CreatedAt)
            .Select(m => new MessageDto(m.Id, m.RepairerId, m.Repairer.Name, m.Body, m.SentBy, m.CreatedAt,
                m.Status, m.Attempts, m.DeliveredAt, m.LastError)).ToList());
}
