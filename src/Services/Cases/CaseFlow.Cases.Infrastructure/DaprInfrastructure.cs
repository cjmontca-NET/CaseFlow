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

    public async Task SaveAsync(Case @case, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(@case);
        await dapr.SaveStateAsync(StoreName, Key(@case.Id), @case.ToSnapshot(), cancellationToken: ct);
        await AddToIndexAsync(@case.Id, ct);
    }

    public async Task<IReadOnlyList<Case>> ListAsync(CancellationToken ct)
    {
        var ids = await dapr.GetStateAsync<HashSet<Guid>?>(StoreName, IndexKey, cancellationToken: ct);
        if (ids is null or { Count: 0 })
            return [];

        var items = await dapr.GetBulkStateAsync<CaseSnapshot?>(
            StoreName, [.. ids.Select(Key)], parallelism: null, cancellationToken: ct);
        return [.. items.Where(i => i.Value is not null).Select(i => Case.Rehydrate(i.Value!))];
    }

    /// <summary>
    /// State stores cannot list keys, so the ids are kept under one key (ADR 0006). The ETag stops
    /// concurrent submissions from overwriting each other.
    /// </summary>
    private async Task AddToIndexAsync(Guid id, CancellationToken ct)
    {
        var options = new StateOptions { Concurrency = ConcurrencyMode.FirstWrite };
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var (ids, etag) = await dapr.GetStateAndETagAsync<HashSet<Guid>?>(StoreName, IndexKey, cancellationToken: ct);
            ids ??= [];
            if (!ids.Add(id) || await dapr.TrySaveStateAsync(StoreName, IndexKey, ids, etag, options, cancellationToken: ct))
                return;
        }
    }

    private const string IndexKey = "case-index";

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
