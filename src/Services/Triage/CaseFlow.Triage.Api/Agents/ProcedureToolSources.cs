using Microsoft.Extensions.Options;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Client;

namespace CaseFlow.Triage.Api.Agents;

/// <summary>Where the triage agent gets its catalogue tools from (ADR 0008).</summary>
public interface IProcedureToolSource
{
    ValueTask<IReadOnlyList<AITool>> GetToolsAsync(CancellationToken ct);
}

/// <summary>The catalogue in this process, as function-calling tools. For tests and the evaluation suite.</summary>
public sealed class LocalProcedureTools(ProcedureCatalog catalog) : IProcedureToolSource
{
    public ValueTask<IReadOnlyList<AITool>> GetToolsAsync(CancellationToken ct) =>
        ValueTask.FromResult<IReadOnlyList<AITool>>(
            [AIFunctionFactory.Create(catalog.ListProcedures), AIFunctionFactory.Create(catalog.GetProcedureRequirements)]);
}

public sealed class McpProcedureToolsOptions
{
    /// <summary>The Procedures MCP server. The host name is resolved by Aspire service discovery.</summary>
    public string Endpoint { get; set; } = "http://procedures-mcp/mcp";
}

/// <summary>
/// The catalogue tools served by the Procedures MCP server. The connection opens on first use and is kept;
/// if the server is not up yet the call fails and the next case tries again.
/// </summary>
public sealed class McpProcedureTools(IHttpClientFactory httpClients, IOptions<McpProcedureToolsOptions> options)
    : IProcedureToolSource, IAsyncDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private McpClient? _client;
    private IReadOnlyList<AITool>? _tools;

    public async ValueTask<IReadOnlyList<AITool>> GetToolsAsync(CancellationToken ct)
    {
        if (_tools is not null)
            return _tools;

        await _gate.WaitAsync(ct);
        try
        {
            if (_tools is not null)
                return _tools;

            var transport = new HttpClientTransport(
                new HttpClientTransportOptions { Endpoint = new Uri(options.Value.Endpoint), Name = "procedures-mcp" },
                httpClients.CreateClient(),
                ownsHttpClient: true);
            _client = await McpClient.CreateAsync(transport, cancellationToken: ct);
            _tools = [.. await _client.ListToolsAsync(cancellationToken: ct)];
            return _tools;
        }
        catch
        {
            if (_client is not null)
                await _client.DisposeAsync();
            _client = null;
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_client is not null)
            await _client.DisposeAsync();
        _gate.Dispose();
    }
}
