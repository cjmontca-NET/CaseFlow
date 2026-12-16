using Azure;
using Azure.Data.Tables;

namespace CaseFlow.Audit.Functions;

/// <summary>
/// The audit trail in Table Storage (Azurite locally). Entries are only ever added: there is no update or delete.
/// </summary>
public sealed class AuditStore(TableClient table)
{
    public const string TableName = "audit";

    /// <summary>Adds an entry. A redelivered event has the same keys, so it is not recorded twice.</summary>
    public async Task AppendAsync(AuditEntry entry, CancellationToken ct)
    {
        await table.CreateIfNotExistsAsync(ct);
        try
        {
            await table.AddEntityAsync(new TableEntity(entry.CaseId.ToString("N"), entry.EventId.ToString("N"))
            {
                ["At"] = entry.At,
                ["Action"] = entry.Action,
                ["Actor"] = entry.Actor,
                ["Detail"] = entry.Detail
            }, ct);
        }
        catch (RequestFailedException e) when (e.Status == 409)
        {
            // Already recorded.
        }
    }

    /// <summary>The entries of one case, oldest first.</summary>
    public async Task<IReadOnlyList<AuditEntry>> ListAsync(Guid caseId, CancellationToken ct)
    {
        await table.CreateIfNotExistsAsync(ct);
        var entries = new List<AuditEntry>();
        var partition = caseId.ToString("N");
        await foreach (var row in table.QueryAsync<TableEntity>(e => e.PartitionKey == partition, cancellationToken: ct))
        {
            entries.Add(new AuditEntry(
                caseId, Guid.Parse(row.RowKey), row.GetDateTimeOffset("At")!.Value,
                row.GetString("Action"), row.GetString("Actor"), row.GetString("Detail")));
        }

        return [.. entries.OrderBy(e => e.At)];
    }
}
