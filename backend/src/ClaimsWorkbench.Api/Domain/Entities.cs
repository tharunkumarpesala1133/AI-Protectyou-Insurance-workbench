namespace ClaimsWorkbench.Api.Domain;

public class Adjuster
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
}

public class Repairer
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string City { get; set; } = "";
}

public class Claimant
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
}

public class Policy
{
    public int Id { get; set; }
    public string PolicyNumber { get; set; } = "";
    public string Market { get; set; } = "";
    public ClaimType CoverType { get; set; }
    public decimal CoverageLimit { get; set; }
    public decimal Excess { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
}

public class Claim
{
    public int Id { get; set; }
    public string ClaimNumber { get; set; } = "";
    public ClaimType Type { get; set; }
    public ClaimStatus Status { get; set; } = ClaimStatus.New;
    public Priority Priority { get; set; } = Priority.Medium;
    public string Description { get; set; } = "";
    public DateTime LossDate { get; set; }
    public DateTime ReportedDate { get; set; }
    public DateTime UpdatedAt { get; set; }

    public int ClaimantId { get; set; }
    public Claimant Claimant { get; set; } = null!;
    public int PolicyId { get; set; }
    public Policy Policy { get; set; } = null!;
    public int? AdjusterId { get; set; }
    public Adjuster? Adjuster { get; set; }
    public int? RepairerId { get; set; }
    public Repairer? Repairer { get; set; }

    /// <summary>Amount set aside for the expected total cost of the claim.</summary>
    public decimal Reserve { get; set; }
    public decimal Paid { get; set; }
    public decimal Outstanding => Reserve - Paid;

    /// <summary>Optimistic concurrency token, incremented on every write to the claim.</summary>
    public int Version { get; set; } = 1;

    public List<ClaimEvent> Events { get; set; } = [];
    public List<ClaimDocument> Documents { get; set; } = [];
    public List<RepairerMessage> Messages { get; set; } = [];
}

/// <summary>Append-only audit trail entry.</summary>
public class ClaimEvent
{
    public int Id { get; set; }
    public int ClaimId { get; set; }
    public ClaimEventType Type { get; set; }
    public string Summary { get; set; } = "";
    public string Actor { get; set; } = "";
    public DateTime OccurredAt { get; set; }
}

public class ClaimDocument
{
    public int Id { get; set; }
    public int ClaimId { get; set; }
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long SizeBytes { get; set; }
    public string Category { get; set; } = "Other";
    public string StorageKey { get; set; } = "";
    public string UploadedBy { get; set; } = "";
    public DateTime UploadedAt { get; set; }
}

/// <summary>Also the outbox row: delivery to the repairer happens asynchronously.</summary>
public class RepairerMessage
{
    public int Id { get; set; }
    public int ClaimId { get; set; }
    public int RepairerId { get; set; }
    public Repairer Repairer { get; set; } = null!;
    public string Body { get; set; } = "";
    public string SentBy { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public MessageStatus Status { get; set; } = MessageStatus.Pending;
    public int Attempts { get; set; }
    public DateTime NextAttemptAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public string? LastError { get; set; }
}
