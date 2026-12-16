namespace CaseFlow.Audit.Functions;

/// <summary>One thing that happened to a case: what, who did it and when.</summary>
public sealed record AuditEntry(Guid CaseId, Guid EventId, DateTimeOffset At, string Action, string Actor, string Detail);
