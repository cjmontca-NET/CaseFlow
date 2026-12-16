namespace CaseFlow.Contracts;

/// <summary>Names shared by publishers and subscribers. Keep them stable: they are a public contract.</summary>
public static class Topics
{
    public const string PubSubName = "pubsub";
    public const string CaseSubmitted = "case-submitted";
    public const string CaseTriaged = "case-triaged";
    public const string CaseStatusChanged = "case-status-changed";
}

/// <summary>Base type for every message that crosses a service boundary.</summary>
public abstract record IntegrationEvent
{
    public Guid EventId { get; init; } = Guid.NewGuid();
    public DateTimeOffset OccurredAt { get; init; } = DateTimeOffset.UtcNow;
}

/// <summary>A citizen has submitted a new request (Cases → Triage).</summary>
public sealed record CaseSubmittedIntegrationEvent(
    Guid CaseId,
    string Reference,
    string Subject,
    string Description) : IntegrationEvent
{
    /// <summary>Identifier of the user who submitted it, for the audit trail.</summary>
    public string? SubmittedBy { get; init; }
}

/// <summary>The triage agent has classified a case (Triage → Cases).</summary>
public sealed record CaseTriagedIntegrationEvent(
    Guid CaseId,
    string ProcedureCode,
    string Priority,
    string Summary,
    double Confidence,
    IReadOnlyList<string> MissingInformation) : IntegrationEvent;

/// <summary>A case moved to another status (Cases → Audit): after the AI triage and after a human review.</summary>
public sealed record CaseStatusChangedIntegrationEvent(
    Guid CaseId,
    string Status,
    string Actor,
    string Detail) : IntegrationEvent;
