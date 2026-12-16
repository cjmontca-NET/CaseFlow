using CaseFlow.Cases.Domain.Common;

namespace CaseFlow.Cases.Domain.Cases;

/// <summary>
/// A request submitted by a citizen to a public administration.
/// Business rule: an AI triage is only accepted automatically when its confidence reaches the
/// configured threshold and no information is missing; otherwise a civil servant must review it
/// (human-in-the-loop).
/// </summary>
public sealed class Case : AggregateRoot
{
    private readonly List<StatusChange> _history = [];

    private Case() { } // for serializers

    public string Reference { get; private init; } = string.Empty;
    /// <summary>Identifier of the signed-in user who submitted it. Null for cases stored before there was authentication.</summary>
    public string? SubmittedBy { get; private init; }
    public string ApplicantName { get; private init; } = string.Empty;
    public string ApplicantEmail { get; private init; } = string.Empty;
    public string Subject { get; private init; } = string.Empty;
    public string Description { get; private init; } = string.Empty;
    public DateTimeOffset SubmittedAt { get; private init; }
    public CaseStatus Status { get; private set; }
    public TriageDecision? Triage { get; private set; }
    public bool TriagedByHuman { get; private set; }
    public IReadOnlyList<StatusChange> History => _history.AsReadOnly();

    public static Case Submit(string submittedBy, string applicantName, string applicantEmail, string subject, string description, TimeProvider clock)
    {
        if (string.IsNullOrWhiteSpace(submittedBy)) throw new DomainException("The submitting user is required.");
        if (string.IsNullOrWhiteSpace(applicantName)) throw new DomainException("Applicant name is required.");
        if (string.IsNullOrWhiteSpace(applicantEmail) || !applicantEmail.Contains('@')) throw new DomainException("A valid applicant email is required.");
        if (string.IsNullOrWhiteSpace(subject)) throw new DomainException("Subject is required.");
        if (string.IsNullOrWhiteSpace(description) || description.Length < 20) throw new DomainException("Description must have at least 20 characters.");

        var now = clock.GetUtcNow();
        var id = Guid.CreateVersion7(now);
        var @case = new Case
        {
            Id = id,
            Reference = $"EXP-{now:yyyy}-{id.ToString("N")[^8..].ToUpperInvariant()}",
            SubmittedBy = submittedBy,
            ApplicantName = applicantName.Trim(),
            ApplicantEmail = applicantEmail.Trim(),
            Subject = subject.Trim(),
            Description = description.Trim(),
            SubmittedAt = now,
            Status = CaseStatus.Submitted
        };
        @case._history.Add(new StatusChange(CaseStatus.Submitted, now, "Submitted by applicant"));
        @case.Raise(new CaseSubmitted(@case.Id, @case.Reference, @case.Subject, @case.Description));
        return @case;
    }

    /// <summary>Applies the decision proposed by the triage agent.</summary>
    public void ApplyAutomaticTriage(TriageDecision decision, double confidenceThreshold, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(decision);
        if (Status != CaseStatus.Submitted)
            throw new DomainException($"Automatic triage is only allowed for submitted cases (current: {Status}).");

        Triage = decision;
        TriagedByHuman = false;

        var accepted = decision.Confidence >= confidenceThreshold && decision.MissingInformation.Count == 0;
        ChangeStatus(
            accepted ? CaseStatus.Triaged : CaseStatus.PendingHumanReview,
            accepted
                ? $"Triaged by AI agent (confidence {decision.Confidence:P0})"
                : $"Sent to human review (confidence {decision.Confidence:P0}, missing info: {decision.MissingInformation.Count})",
            clock);
    }

    /// <summary>A civil servant confirms or corrects the triage.</summary>
    public void CompleteHumanReview(TriageDecision decision, string reviewer, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(decision);
        if (Status != CaseStatus.PendingHumanReview)
            throw new DomainException($"Only cases pending human review can be reviewed (current: {Status}).");
        if (string.IsNullOrWhiteSpace(reviewer)) throw new DomainException("Reviewer is required.");

        Triage = decision;
        TriagedByHuman = true;
        ChangeStatus(CaseStatus.Triaged, $"Reviewed by {reviewer}", clock);
    }

    public void Close(string reason, TimeProvider clock)
    {
        if (Status == CaseStatus.Closed) throw new DomainException("Case is already closed.");
        ChangeStatus(CaseStatus.Closed, reason, clock);
    }

    private void ChangeStatus(CaseStatus to, string reason, TimeProvider clock)
    {
        var from = Status;
        Status = to;
        _history.Add(new StatusChange(to, clock.GetUtcNow(), reason));
        Raise(new CaseStatusChanged(Id, from, to, reason));
    }

    /// <summary>Rebuilds the aggregate from persisted state (no events raised).</summary>
    public static Case Rehydrate(CaseSnapshot s)
    {
        ArgumentNullException.ThrowIfNull(s);
        var @case = new Case
        {
            Id = s.Id,
            Reference = s.Reference,
            SubmittedBy = s.SubmittedBy,
            ApplicantName = s.ApplicantName,
            ApplicantEmail = s.ApplicantEmail,
            Subject = s.Subject,
            Description = s.Description,
            SubmittedAt = s.SubmittedAt,
            Status = s.Status,
            Triage = s.Triage,
            TriagedByHuman = s.TriagedByHuman
        };
        @case._history.AddRange(s.History);
        return @case;
    }

    public CaseSnapshot ToSnapshot() => new(
        Id, Reference, ApplicantName, ApplicantEmail, Subject, Description, SubmittedAt, Status, Triage, TriagedByHuman, [.. _history], SubmittedBy);
}

public sealed record StatusChange(CaseStatus Status, DateTimeOffset At, string Reason);

/// <summary>Persistence-friendly representation of the aggregate.</summary>
public sealed record CaseSnapshot(
    Guid Id,
    string Reference,
    string ApplicantName,
    string ApplicantEmail,
    string Subject,
    string Description,
    DateTimeOffset SubmittedAt,
    CaseStatus Status,
    TriageDecision? Triage,
    bool TriagedByHuman,
    List<StatusChange> History,
    string? SubmittedBy = null);
