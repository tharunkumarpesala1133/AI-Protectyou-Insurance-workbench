namespace ClaimsWorkbench.Api.Domain;

public enum ClaimType { Motor, Property }

public enum ClaimStatus { New, Triage, Investigating, Approved, Settled, Closed, Rejected }

public enum Priority { Low, Medium, High }

public enum ClaimEventType
{
    Created, StatusChanged, ReserveChanged, PaymentRecorded, Assigned,
    DocumentAttached, MessageQueued, MessageDelivered, MessageFailed
}

public enum MessageStatus { Pending, Sent, Failed }
