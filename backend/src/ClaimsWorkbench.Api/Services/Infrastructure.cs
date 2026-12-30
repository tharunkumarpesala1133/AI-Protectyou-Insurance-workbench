using ClaimsWorkbench.Api.Domain;

namespace ClaimsWorkbench.Api.Services;

/// <summary>Stores uploaded files outside the database; only a storage key is persisted.</summary>
public interface IDocumentStore
{
    Task<string> SaveAsync(int claimId, Stream content, string extension, CancellationToken ct);
    Stream OpenRead(string storageKey);
    void Delete(string storageKey);
}

public sealed class LocalDocumentStore(IConfiguration config) : IDocumentStore
{
    private readonly string _root = Path.GetFullPath(config["Storage:Root"] ?? "data/uploads");

    public async Task<string> SaveAsync(int claimId, Stream content, string extension, CancellationToken ct)
    {
        // The client's file name is never used in the path (prevents path traversal).
        var key = $"{claimId}/{Guid.NewGuid():N}{extension}";
        var full = Path.Combine(_root, key);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await using var fs = File.Create(full);
        await content.CopyToAsync(fs, ct);
        return key;
    }

    public Stream OpenRead(string storageKey)
    {
        var full = Path.GetFullPath(Path.Combine(_root, storageKey));
        if (!full.StartsWith(_root, StringComparison.Ordinal) || !File.Exists(full))
            throw new NotFoundException("Document content not found.");
        return File.OpenRead(full);
    }

    public void Delete(string storageKey)
    {
        var full = Path.GetFullPath(Path.Combine(_root, storageKey));
        if (full.StartsWith(_root, StringComparison.Ordinal) && File.Exists(full)) File.Delete(full);
    }
}

/// <summary>Delivery channel to partner repairers (email/EDI in real life; simulated here).</summary>
public interface IRepairerGateway
{
    Task DeliverAsync(RepairerMessage message, CancellationToken ct);
}

public sealed class SimulatedRepairerGateway(ILogger<SimulatedRepairerGateway> log) : IRepairerGateway
{
    public async Task DeliverAsync(RepairerMessage message, CancellationToken ct)
    {
        await Task.Delay(200, ct); // pretend network latency
        // Demo hook: a body containing [fail] simulates a repairer outage.
        if (message.Body.Contains("[fail]", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Repairer endpoint unavailable (simulated).");
        log.LogInformation("Delivered message {Id} to repairer {Repairer}", message.Id, message.RepairerId);
    }
}
