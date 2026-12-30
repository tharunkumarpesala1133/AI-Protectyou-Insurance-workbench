using ClaimsWorkbench.Api.Domain;

namespace ClaimsWorkbench.Api.Contracts;

// ---- Requests ----
public record ClaimQuery(
    ClaimStatus? Status = null, int? AdjusterId = null, ClaimType? Type = null, Priority? Priority = null,
    bool? Overdue = null, string? Q = null, string? Sort = null, int Page = 1, int PageSize = 20);

public record ChangeStatusRequest(ClaimStatus ToStatus, int ExpectedVersion, string? Reason);
public record AddCommentRequest(string Comment, int ExpectedVersion);
public record SetReserveRequest(decimal Amount, int ExpectedVersion, string? Reason);
public record RecordPaymentRequest(decimal Amount, int ExpectedVersion, string? Note);
public record AssignRequest(int? AdjusterId, int ExpectedVersion);
public record SendMessageRequest(int RepairerId, string Body);
public record CreateFnolRequest(
    int PolicyId, string ClaimantName, string ClaimantEmail, string ClaimantPhone, DateTime LossDate, string Description);

// ---- Responses ----
public record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public record ClaimSummaryDto(
    int Id, string ClaimNumber, ClaimType Type, ClaimStatus Status, Priority Priority,
    string ClaimantName, string PolicyNumber, int? AdjusterId, string? AdjusterName,
    decimal Reserve, decimal Paid, decimal Outstanding,
    DateTime LossDate, DateTime ReportedDate, DateTime UpdatedAt, int AgeDays, bool IsOverdue, int Version);

public record ClaimantDto(int Id, string FullName, string Email, string Phone);
public record PolicyDto(int Id, string PolicyNumber, string Market, ClaimType CoverType,
    decimal CoverageLimit, decimal Excess, DateTime StartDate, DateTime EndDate);
public record RepairerDto(int Id, string Name, string Email, string City);
public record AdjusterDto(int Id, string Name, string Email);
public record EventDto(int Id, ClaimEventType Type, string Summary, string Actor, DateTime OccurredAt);
public record DocumentDto(int Id, string FileName, string ContentType, long SizeBytes, string Category,
    string UploadedBy, DateTime UploadedAt);
public record MessageDto(int Id, int RepairerId, string RepairerName, string Body, string SentBy,
    DateTime CreatedAt, MessageStatus Status, int Attempts, DateTime? DeliveredAt, string? LastError);

public record ClaimDetailDto(
    ClaimSummaryDto Summary, string Description, ClaimantDto Claimant, PolicyDto Policy, RepairerDto? Repairer,
    decimal PolicyHeadroom, IReadOnlyList<ClaimStatus> AllowedTransitions,
    IReadOnlyList<EventDto> Events, IReadOnlyList<DocumentDto> Documents, IReadOnlyList<MessageDto> Messages);

public record StatusCount(ClaimStatus Status, int Count);

public record WorkbenchSummaryDto(
    int OpenClaims, int OverdueClaims, int HighPriorityOpen,
    decimal TotalReserve, decimal TotalPaid, decimal OutstandingExposure,
    IReadOnlyList<StatusCount> ByStatus, DateTime GeneratedAt);
