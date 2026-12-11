using CaseFlow.Cases.Application;
using CaseFlow.Cases.Domain.Cases;
using CaseFlow.Contracts;
using Dapr.Client;
using Microsoft.Extensions.DependencyInjection;

namespace CaseFlow.Cases.Infrastructure;

/// <summary>
/// Persists cases through the Dapr state store building block. Locally it is Redis;
/// in Azure the same code runs against Cosmos DB by swapping the component YAML.
/// </summary>
public sealed class DaprCaseRepository(DaprClient dapr) : ICaseRepository
{
    public const string StoreName = "statestore";

    public async Task<Case?> GetAsync(Guid id, CancellationToken ct)
    {
        var snapshot = await dapr.GetStateAsync<CaseSnapshot?>(StoreName, Key(id), cancellationToken: ct);
        return snapshot is null ? null : Case.Rehydrate(snapshot);
    }

    public Task SaveAsync(Case @case, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(@case);
        return dapr.SaveStateAsync(StoreName, Key(@case.Id), @case.ToSnapshot(), cancellationToken: ct);
    }

    private static string Key(Guid id) => $"case-{id:N}";
}

public sealed class DaprEventPublisher(DaprClient dapr) : IEventPublisher
{
    public Task PublishAsync<TEvent>(string topic, TEvent integrationEvent, CancellationToken ct) where TEvent : IntegrationEvent =>
        dapr.PublishEventAsync(Topics.PubSubName, topic, integrationEvent, ct);
}

public static class DependencyInjection
{
    public static IServiceCollection AddCasesInfrastructure(this IServiceCollection services)
    {
        services.AddDaprClient();
        services.AddScoped<ICaseRepository, DaprCaseRepository>();
        services.AddScoped<IEventPublisher, DaprEventPublisher>();
        return services;
    }
}
