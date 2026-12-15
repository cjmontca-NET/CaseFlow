using CaseFlow.Cases.Domain.Cases;
using CaseFlow.Contracts;

namespace CaseFlow.Cases.Application;

public interface ICaseRepository
{
    Task<Case?> GetAsync(Guid id, CancellationToken ct);
    Task SaveAsync(Case @case, CancellationToken ct);
    Task<IReadOnlyList<Case>> ListAsync(CancellationToken ct);
}

public interface IEventPublisher
{
    Task PublishAsync<TEvent>(string topic, TEvent integrationEvent, CancellationToken ct) where TEvent : IntegrationEvent;
}

public sealed class TriageOptions
{
    public const string SectionName = "Triage";

    /// <summary>Minimum confidence (0–1) to accept an AI triage without human review.</summary>
    public double AutoAcceptThreshold { get; set; } = 0.8;
}
