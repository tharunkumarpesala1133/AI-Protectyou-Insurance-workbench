using ClaimsWorkbench.Api.Data;
using ClaimsWorkbench.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClaimsWorkbench.Api.Services;

/// <summary>Delivers pending repairer messages with retry and back-off (transactional outbox pattern).</summary>
public class OutboxProcessor(WorkbenchDb db, IRepairerGateway gateway, TimeProvider clock)
{
    public const int MaxAttempts = 3;

    public async Task<int> ProcessBatchAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var due = await db.Messages.Include(m => m.Repairer)
            .Where(m => m.Status == MessageStatus.Pending && m.NextAttemptAt <= now)
            .OrderBy(m => m.NextAttemptAt).Take(20).ToListAsync(ct);

        foreach (var m in due)
        {
            m.Attempts++;
            try
            {
                await gateway.DeliverAsync(m, ct);
                m.Status = MessageStatus.Sent;
                m.DeliveredAt = clock.GetUtcNow().UtcDateTime;
                m.LastError = null;
                AddEvent(m, ClaimEventType.MessageDelivered, $"Message delivered to {m.Repairer.Name}");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                m.LastError = ex.Message;
                if (m.Attempts >= MaxAttempts)
                {
                    m.Status = MessageStatus.Failed;
                    AddEvent(m, ClaimEventType.MessageFailed,
                        $"Message to {m.Repairer.Name} failed after {m.Attempts} attempts: {ex.Message}");
                }
                else m.NextAttemptAt = clock.GetUtcNow().UtcDateTime.AddSeconds(5 * m.Attempts); // linear back-off
            }
        }
        await db.SaveChangesAsync(ct);
        return due.Count;
    }

    private void AddEvent(RepairerMessage m, ClaimEventType type, string summary) =>
        db.ClaimEvents.Add(new ClaimEvent
        {
            ClaimId = m.ClaimId, Type = type, Summary = summary, Actor = "System",
            OccurredAt = clock.GetUtcNow().UtcDateTime,
        });
}

public class OutboxWorker(IServiceScopeFactory scopes, IConfiguration config, ILogger<OutboxWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        if (config.GetValue("Outbox:Enabled", true) is false) return;
        while (!stop.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().ProcessBatchAsync(stop);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Outbox cycle failed; will retry");
            }
            try { await Task.Delay(TimeSpan.FromSeconds(2), stop); } catch (OperationCanceledException) { }
        }
    }
}
