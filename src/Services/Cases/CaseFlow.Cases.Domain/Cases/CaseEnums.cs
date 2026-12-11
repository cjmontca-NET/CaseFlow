namespace CaseFlow.Cases.Domain.Cases;

public enum CaseStatus
{
    Submitted,
    Triaged,
    PendingHumanReview,
    Closed
}

public enum CasePriority
{
    Low,
    Normal,
    High,
    Urgent
}
