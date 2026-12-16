using CaseFlow.Cases.Domain.Cases;
using CaseFlow.Contracts;

namespace CaseFlow.Cases.Application;

public interface ICaseRepository
{
    Task<Case?> GetAsync(Guid id, CancellationToken ct);
    /// <summary>
    /// Stores a new case and publishes its event as one unit (transactional outbox, ADR 0009): either both
    /// happen or neither does. The event is delivered at least once.
    /// </summary>
    Task AddAsync(Case @case, CaseSubmittedIntegrationEvent submitted, CancellationToken ct);

    /// <summary>Stores the changes of an existing case.</summary>
    Task SaveAsync(Case @case, CancellationToken ct);
    Task<IReadOnlyList<Case>> ListAsync(CancellationToken ct);
}

public sealed class TriageOptions
{
    public const string SectionName = "Triage";

    /// <summary>Minimum confidence (0–1) to accept an AI triage without human review.</summary>
    public double AutoAcceptThreshold { get; set; } = 0.8;
}
