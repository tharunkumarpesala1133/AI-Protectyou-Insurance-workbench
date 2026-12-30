using System.Linq.Expressions;

namespace ClaimsWorkbench.Api.Domain;

/// <summary>Pure business rules: the status state machine and SLA definition.</summary>
public static class ClaimWorkflow
{
    private static readonly Dictionary<ClaimStatus, ClaimStatus[]> Transitions = new()
    {
        [ClaimStatus.New] = [ClaimStatus.Triage, ClaimStatus.Rejected],
        [ClaimStatus.Triage] = [ClaimStatus.Investigating, ClaimStatus.WaitingForInformation, ClaimStatus.Rejected],
        [ClaimStatus.Investigating] = [ClaimStatus.Approved, ClaimStatus.WaitingForInformation, ClaimStatus.Rejected],
        [ClaimStatus.Approved] = [ClaimStatus.Settled, ClaimStatus.Investigating],
        [ClaimStatus.Settled] = [ClaimStatus.Closed],
        [ClaimStatus.Closed] = [ClaimStatus.Investigating],   // reopen
        [ClaimStatus.Rejected] = [ClaimStatus.Investigating], // reopen
        [ClaimStatus.WaitingForInformation] = [ClaimStatus.Triage, ClaimStatus.Investigating],
    };

    public static IReadOnlyList<ClaimStatus> AllowedFrom(ClaimStatus from) => Transitions[from];

    public static bool IsOpen(ClaimStatus s) => s is not (ClaimStatus.Closed or ClaimStatus.Rejected);

    public static bool IsReopen(ClaimStatus from, ClaimStatus to) =>
        from is ClaimStatus.Closed or ClaimStatus.Rejected && to == ClaimStatus.Investigating;

    /// <summary>Throws <see cref="RuleViolationException"/> if the transition is not allowed for this claim.</summary>
    public static void ValidateTransition(Claim claim, ClaimStatus to, string? reason)
    {
        if (!Transitions[claim.Status].Contains(to))
            throw new RuleViolationException($"A claim cannot move from {claim.Status} to {to}.");

        if ((to == ClaimStatus.Rejected || IsReopen(claim.Status, to)) && string.IsNullOrWhiteSpace(reason))
            throw new RuleViolationException("A reason is required to reject or reopen a claim.");

        if (to == ClaimStatus.Approved)
        {
            if (!claim.Documents.Any(d => d.Category.Equals("Photo", StringComparison.OrdinalIgnoreCase)))
                throw new RuleViolationException("Attach at least one damage photo before approving.");
            if (!claim.Documents.Any(d =>
                    d.Category.Equals("Estimate", StringComparison.OrdinalIgnoreCase)
                    || d.Category.Equals("Invoice", StringComparison.OrdinalIgnoreCase)))
                throw new RuleViolationException("Attach a repair estimate or invoice before approving.");
            if (claim.Reserve <= 0)
                throw new RuleViolationException("Set a reserve greater than zero before approving.");
        }

        if (to == ClaimStatus.Settled && claim.Paid <= 0)
            throw new RuleViolationException("Record a payment before settling.");
    }

    // SLA: new claims need triage within 2 days; other open claims must be touched within 7 days.
    public const int NewClaimSlaDays = 2;
    public const int StaleClaimDays = 7;

    /// <summary>In-memory twin of <see cref="OverdueExpr"/> (kept next to it; a test asserts they agree).</summary>
    public static bool IsOverdue(Claim c, DateTime now) =>
        (c.Status == ClaimStatus.New && c.ReportedDate < now.AddDays(-NewClaimSlaDays))
        || (c.Status is not (ClaimStatus.New or ClaimStatus.Closed or ClaimStatus.Rejected)
            && c.UpdatedAt < now.AddDays(-StaleClaimDays));

    /// <summary>Translatable to SQL so the overdue filter works with paging.</summary>
    public static Expression<Func<Claim, bool>> OverdueExpr(DateTime now)
    {
        var newCutoff = now.AddDays(-NewClaimSlaDays);
        var staleCutoff = now.AddDays(-StaleClaimDays);
        return c => (c.Status == ClaimStatus.New && c.ReportedDate < newCutoff)
                    || (c.Status != ClaimStatus.New && c.Status != ClaimStatus.Closed
                        && c.Status != ClaimStatus.Rejected && c.UpdatedAt < staleCutoff);
    }
}
