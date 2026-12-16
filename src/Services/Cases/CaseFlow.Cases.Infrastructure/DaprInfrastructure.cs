using System.Text.Json;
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

    /// <summary>
    /// One state transaction with two operations on the same key: the snapshot that is stored, and an outbox
    /// projection that is not stored but published to the topic set in the state store component (ADR 0009).
    /// </summary>
    public async Task AddAsync(Case @case, CaseSubmittedIntegrationEvent submitted, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(@case);
        ArgumentNullException.ThrowIfNull(submitted);

        // Indexed first: if the transaction then fails, the listing skips an id that has no case.
        // The other order could store a case that is never listed.
        await AddToIndexAsync(@case.Id, ct);

        var key = Key(@case.Id);
        var projection = new Dictionary<string, string>
        {
            ["outbox.projection"] = "true",
            ["contentType"] = "application/json"
        };
        await dapr.ExecuteStateTransactionAsync(
            StoreName,
            [
                new StateTransactionRequest(key, Serialize(@case.ToSnapshot()), StateOperationType.Upsert),
                new StateTransactionRequest(key, Serialize(submitted), StateOperationType.Upsert, metadata: projection)
            ],
            cancellationToken: ct);
    }

    public async Task SaveAsync(Case @case, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(@case);
        await dapr.SaveStateAsync(StoreName, Key(@case.Id), @case.ToSnapshot(), cancellationToken: ct);
    }

    private byte[] Serialize<T>(T value) => JsonSerializer.SerializeToUtf8Bytes(value, dapr.JsonSerializerOptions);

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

public static class DependencyInjection
{
    public static IServiceCollection AddCasesInfrastructure(this IServiceCollection services)
    {
        services.AddDaprClient();
        services.AddScoped<ICaseRepository, DaprCaseRepository>();
        return services;
    }
}
