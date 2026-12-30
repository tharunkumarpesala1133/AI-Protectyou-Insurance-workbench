using ClaimsWorkbench.Api.Contracts;
using ClaimsWorkbench.Api.Data;
using ClaimsWorkbench.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClaimsWorkbench.Api.Endpoints;

public static class ClaimEndpoints
{
    /// <summary>Until real auth exists, the caller identifies itself with an X-Actor header (audit trail only).</summary>
    private static string Actor(HttpContext ctx) =>
        ctx.Request.Headers["X-Actor"].FirstOrDefault() is { Length: > 0 and <= 100 } a ? a : "Adjuster";

    public static void MapWorkbenchApi(this WebApplication app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/adjusters", async (WorkbenchDb db, CancellationToken ct) =>
            await db.Adjusters.AsNoTracking().OrderBy(a => a.Name)
                .Select(a => new AdjusterDto(a.Id, a.Name, a.Email)).ToListAsync(ct));

        api.MapGet("/repairers", async (WorkbenchDb db, CancellationToken ct) =>
            await db.Repairers.AsNoTracking().OrderBy(r => r.Name)
                .Select(r => new RepairerDto(r.Id, r.Name, r.Email, r.City)).ToListAsync(ct));

        api.MapGet("/workbench/summary", (int? adjusterId, ClaimService svc, CancellationToken ct) =>
            svc.SummaryAsync(adjusterId, ct));

        api.MapGet("/intake/policies", async (WorkbenchDb db, TimeProvider clock, CancellationToken ct) =>
        {
            var today = clock.GetUtcNow().UtcDateTime.Date;
            return await db.Policies.AsNoTracking()
                .Where(p => p.StartDate <= today && p.EndDate >= today)
                .OrderBy(p => p.PolicyNumber)
                .Select(p => new PolicyDto(p.Id, p.PolicyNumber, p.Market, p.CoverType,
                    p.CoverageLimit, p.Excess, p.StartDate, p.EndDate))
                .ToListAsync(ct);
        });

        api.MapPost("/intake/claims", async (
            CreateFnolRequest request, HttpContext ctx, ClaimService svc, CancellationToken ct) =>
        {
            var claim = await svc.CreateFnolAsync(request, Actor(ctx), ct);
            return Results.Created($"/api/claims/{claim.Summary.Id}", claim);
        });

        var claims = api.MapGroup("/claims");

        claims.MapGet("/", ([AsParameters] ClaimQuery q, ClaimService svc, CancellationToken ct) => svc.ListAsync(q, ct));
        claims.MapGet("/{id:int}", (int id, ClaimService svc, CancellationToken ct) => svc.GetAsync(id, ct));

        claims.MapPost("/{id:int}/status", (int id, ChangeStatusRequest r, HttpContext ctx, ClaimService svc, CancellationToken ct) =>
            svc.ChangeStatusAsync(id, r, Actor(ctx), ct));
        claims.MapPost("/{id:int}/comments", (int id, AddCommentRequest r, HttpContext ctx, ClaimService svc, CancellationToken ct) =>
            svc.AddCommentAsync(id, r, Actor(ctx), ct));
        claims.MapPost("/{id:int}/reserve", (int id, SetReserveRequest r, HttpContext ctx, ClaimService svc, CancellationToken ct) =>
            svc.SetReserveAsync(id, r, Actor(ctx), ct));
        claims.MapPost("/{id:int}/payments", (int id, RecordPaymentRequest r, HttpContext ctx, ClaimService svc, CancellationToken ct) =>
            svc.RecordPaymentAsync(id, r, Actor(ctx), ct));
        claims.MapPost("/{id:int}/assign", (int id, AssignRequest r, HttpContext ctx, ClaimService svc, CancellationToken ct) =>
            svc.AssignAsync(id, r, Actor(ctx), ct));
        claims.MapPost("/{id:int}/messages", (int id, SendMessageRequest r, HttpContext ctx, ClaimService svc, CancellationToken ct) =>
            svc.QueueMessageAsync(id, r, Actor(ctx), ct));

        claims.MapPost("/{id:int}/documents",
            async (int id, IFormFile file, [FromForm] string? category, HttpContext ctx, ClaimService svc, CancellationToken ct) =>
            {
                await using var stream = file.OpenReadStream();
                return await svc.AddDocumentAsync(id, file.FileName, file.ContentType, file.Length, category, stream, Actor(ctx), ct);
            }).DisableAntiforgery();

        claims.MapGet("/{id:int}/documents/{docId:int}/content", async (int id, int docId, ClaimService svc, CancellationToken ct) =>
        {
            var (content, doc) = await svc.OpenDocumentAsync(id, docId, ct);
            return Results.File(content, doc.ContentType, doc.FileName);
        });
    }
}
