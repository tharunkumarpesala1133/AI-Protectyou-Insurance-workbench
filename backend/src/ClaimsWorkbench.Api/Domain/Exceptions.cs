namespace ClaimsWorkbench.Api.Domain;

/// <summary>Resource does not exist (HTTP 404).</summary>
public sealed class NotFoundException(string message) : Exception(message);

/// <summary>Caller's view of the claim is stale (HTTP 409).</summary>
public sealed class ConflictException(string message, int currentVersion) : Exception(message)
{
    public int CurrentVersion { get; } = currentVersion;
}

/// <summary>A business rule was violated (HTTP 422).</summary>
public sealed class RuleViolationException(string message) : Exception(message);
