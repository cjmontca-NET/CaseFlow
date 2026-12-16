using CaseFlow.Cases.Domain.Cases;
using CaseFlow.Contracts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CaseFlow.Cases.Application;

public sealed record SubmitCaseCommand(string ApplicantName, string ApplicantEmail, string Subject, string Description);

public sealed record ReviewCaseCommand(string ProcedureCode, CasePriority Priority, string Summary);

/// <summary>Application use cases for the Cases bounded context.</summary>
public sealed partial class CaseService(
    ICaseRepository repository,
    IOptions<TriageOptions> triageOptions,
    TimeProvider clock,
    ILogger<CaseService> logger)
{
    public async Task<CaseSnapshot> SubmitAsync(SubmitCaseCommand cmd, string submittedBy, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var @case = Case.Submit(submittedBy, cmd.ApplicantName, cmd.ApplicantEmail, cmd.Subject, cmd.Description, clock);
        await repository.AddAsync(
            @case,
            new CaseSubmittedIntegrationEvent(@case.Id, @case.Reference, @case.Subject, @case.Description) { SubmittedBy = submittedBy },
            ct);

        LogSubmitted(@case.Reference);
        @case.ClearDomainEvents();
        return @case.ToSnapshot();
    }

    public async Task<CaseSnapshot?> GetAsync(Guid id, CancellationToken ct) =>
        (await repository.GetAsync(id, ct))?.ToSnapshot();

    /// <summary>Cases newest first, optionally only those in one status.</summary>
    public async Task<IReadOnlyList<CaseSnapshot>> ListAsync(CaseStatus? status, CancellationToken ct) =>
    [
        .. (await repository.ListAsync(ct))
            .Where(c => status is null || c.Status == status)
            .OrderByDescending(c => c.SubmittedAt)
            .Select(c => c.ToSnapshot())
    ];

    /// <summary>Handles the integration event published by the Triage service. Idempotent.</summary>
    public async Task HandleTriagedAsync(CaseTriagedIntegrationEvent evt, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(evt);
        var @case = await repository.GetAsync(evt.CaseId, ct);
        if (@case is null)
        {
            LogUnknownCase(evt.CaseId);
            return;
        }
        if (@case.Status != CaseStatus.Submitted)
        {
            LogDuplicate(evt.CaseId, @case.Status);
            return; // already processed → at-least-once delivery is safe
        }

        var priority = Enum.TryParse<CasePriority>(evt.Priority, ignoreCase: true, out var p) ? p : CasePriority.Normal;
        var decision = new TriageDecision(evt.ProcedureCode, priority, evt.Summary, evt.Confidence, evt.MissingInformation);
        @case.ApplyAutomaticTriage(decision, triageOptions.Value.AutoAcceptThreshold, clock);
        await repository.SaveAsync(@case, StatusChanged(@case, AiActor), ct);
        LogTriaged(@case.Reference, @case.Status);
    }

    public async Task<CaseSnapshot?> ReviewAsync(Guid id, ReviewCaseCommand cmd, string reviewer, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var @case = await repository.GetAsync(id, ct);
        if (@case is null) return null;

        @case.CompleteHumanReview(new TriageDecision(cmd.ProcedureCode, cmd.Priority, cmd.Summary, 1.0), reviewer, clock);
        await repository.SaveAsync(@case, StatusChanged(@case, reviewer), ct);
        return @case.ToSnapshot();
    }

    /// <summary>Who the audit trail names when nobody signed in made the change.</summary>
    public const string AiActor = "ai-agent";

    private static CaseStatusChangedIntegrationEvent StatusChanged(Case @case, string actor) =>
        new(@case.Id, @case.Status.ToString(), actor, $"{@case.History[^1].Reason}; procedure {@case.Triage!.ProcedureCode}");

    [LoggerMessage(LogLevel.Information, "Case {Reference} submitted")]
    private partial void LogSubmitted(string reference);

    [LoggerMessage(LogLevel.Warning, "Triage received for unknown case {CaseId}")]
    private partial void LogUnknownCase(Guid caseId);

    [LoggerMessage(LogLevel.Information, "Ignoring duplicate triage for case {CaseId} in status {Status}")]
    private partial void LogDuplicate(Guid caseId, CaseStatus status);

    [LoggerMessage(LogLevel.Information, "Case {Reference} triaged → {Status}")]
    private partial void LogTriaged(string reference, CaseStatus status);
}
