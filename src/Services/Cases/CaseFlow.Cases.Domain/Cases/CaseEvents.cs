using CaseFlow.Cases.Domain.Common;

namespace CaseFlow.Cases.Domain.Cases;

public sealed record CaseSubmitted(Guid CaseId, string Reference, string Subject, string Description) : IDomainEvent;

public sealed record CaseStatusChanged(Guid CaseId, CaseStatus From, CaseStatus To, string Reason) : IDomainEvent;
