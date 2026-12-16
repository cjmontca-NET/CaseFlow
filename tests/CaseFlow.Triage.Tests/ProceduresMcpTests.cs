using Microsoft.AspNetCore.Builder;
using System.Text.Json;
using CaseFlow.Contracts;
using CaseFlow.Procedures.Mcp;
using CaseFlow.Triage.Api.Agents;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CaseFlow.Triage.Tests;

/// <summary>The catalogue is served over MCP and the triage agent reads it through a real MCP connection (ADR 0008).</summary>
public sealed class ProceduresMcpTests : IAsyncLifetime
{
    private static readonly string[] ToolNames = ["ListProcedures", "GetProcedureRequirements"];

    private WebApplication _server = null!;
    private McpProcedureTools _tools = null!;

    private sealed class Clients : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }

    public async ValueTask InitializeAsync()
    {
        _server = ProceduresMcpServer.Create(["--urls", "http://127.0.0.1:0", "--environment", "Testing"]);
        await _server.StartAsync();
        var address = _server.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        _tools = new McpProcedureTools(
            new Clients(), Options.Create(new McpProcedureToolsOptions { Endpoint = $"{address}{ProceduresMcpServer.Path}" }));
    }

    public async ValueTask DisposeAsync()
    {
        await _tools.DisposeAsync();
        await _server.DisposeAsync();
    }

    [Fact]
    public async Task The_server_offers_the_catalogue_tools_and_answers_them()
    {
        var tools = (await _tools.GetToolsAsync(TestContext.Current.CancellationToken)).OfType<AIFunction>().ToList();

        Assert.Equivalent(ToolNames, tools.Select(t => t.Name));

        var list = await tools.Single(t => t.Name == "ListProcedures").InvokeAsync(cancellationToken: TestContext.Current.CancellationToken);
        var text = JsonSerializer.Serialize(list);
        Assert.All(ProcedureCatalog.All, procedure => Assert.Contains(procedure.Code, text));

        var requirements = await tools.Single(t => t.Name == "GetProcedureRequirements").InvokeAsync(
            new AIFunctionArguments { ["code"] = "PADRON-ALTA" }, TestContext.Current.CancellationToken);
        Assert.Contains("identity document", JsonSerializer.Serialize(requirements));
    }

    [Fact]
    public async Task The_connection_is_opened_once_and_reused()
    {
        var first = await _tools.GetToolsAsync(TestContext.Current.CancellationToken);
        var second = await _tools.GetToolsAsync(TestContext.Current.CancellationToken);

        Assert.Same(first, second);
    }

    /// <summary>Asks for the catalogue once, then answers every step with the same canned replies.</summary>
    private sealed class CatalogueReadingChatClient : IChatClient
    {
        public List<ChatMessage> Seen { get; } = [];
        private int _calls;

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            var list = messages.ToList();
            Seen.AddRange(list);
            var call = Interlocked.Increment(ref _calls) - 1;
            ChatMessage reply = options?.ResponseFormat is ChatResponseFormatJson { SchemaName: { } schema }
                ? new(ChatRole.Assistant, schema switch
                {
                    nameof(InjectionScreening) => JsonSerializer.Serialize(new InjectionScreening([new(1, SentenceKind.Case)])),
                    nameof(TriageClassification) => JsonSerializer.Serialize(new TriageClassification("PADRON-ALTA", "Normal", 0.9)),
                    nameof(RequirementReport) => JsonSerializer.Serialize(new RequirementReport([])),
                    _ => JsonSerializer.Serialize(new ReviewVerdict(true, "fits"))
                })
                : list.Any(m => m.Contents.Any(c => c is FunctionResultContent))
                    ? new(ChatRole.Assistant, "The citizen asks to register in the census.")
                    : options?.Tools is { Count: > 0 } && call <= 2 && !list.Any(m => m.Contents.Any(c => c is FunctionResultContent))
                        ? new(ChatRole.Assistant, [new FunctionCallContent("call-1", "ListProcedures")])
                        : new(ChatRole.Assistant, "The citizen asks to register in the census.");
            return Task.FromResult(new ChatResponse(reply));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }

    [Fact]
    public async Task The_agent_reads_the_catalogue_through_the_mcp_server()
    {
        using var chat = new CatalogueReadingChatClient();
        var agent = new TriageAgent(chat, _tools, NullLoggerFactory.Instance);
        var request = new CaseSubmittedIntegrationEvent(Guid.NewGuid(), "EXP-2026-ABCD1234", "Alta", "Quiero empadronarme en la calle Real 10.");

        var result = await agent.TriageAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal("PADRON-ALTA", result.ProcedureCode);
        // The tool result the model saw came from the MCP server and lists the whole catalogue.
        var toolResult = chat.Seen.SelectMany(m => m.Contents).OfType<FunctionResultContent>().First();
        Assert.All(ProcedureCatalog.All, procedure => Assert.Contains(procedure.Code, JsonSerializer.Serialize(toolResult.Result)));
    }
}
