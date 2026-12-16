using CaseFlow.Contracts;
using CaseFlow.Triage.Api;
using CaseFlow.Triage.Api.Agents;
using Dapr;
using Dapr.Client;
using Microsoft.Extensions.AI;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddCaseFlowAuthentication();
builder.Services.AddOpenApi();
builder.Services.AddDaprClient();

// Local LLM through Ollama (connection injected by Aspire). Swap for Azure OpenAI / OpenAI
// by registering a different IChatClient: the agent code does not change.
builder.AddOllamaApiClient("chat-model").AddChatClient();
builder.Services.AddLlmHttpTimeouts();

// The catalogue tools come from the Procedures MCP server (ADR 0008).
builder.Services.Configure<McpProcedureToolsOptions>(builder.Configuration.GetSection("Procedures:Mcp"));
builder.Services.AddSingleton<IProcedureToolSource, McpProcedureTools>();
builder.Services.AddSingleton<ITriageAgent, TriageAgent>();

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();
app.UseCloudEvents();
app.MapSubscribeHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

// Event-driven entry point: Cases → (case-submitted) → Triage → (case-triaged) → Cases
app.MapPost("/events/case-submitted", async (
        CaseSubmittedIntegrationEvent evt, ITriageAgent agent, DaprClient dapr, CancellationToken ct) =>
    {
        var triaged = await agent.TriageAsync(evt, ct);
        await dapr.PublishEventAsync(Topics.PubSubName, Topics.CaseTriaged, triaged, ct);
        return Results.Ok();
    })
    .WithTopic(Topics.PubSubName, Topics.CaseSubmitted)
    .RequireDaprApiToken()
    .ExcludeFromDescription();

// Synchronous endpoint to try the agent from Scalar without going through pub/sub
app.MapPost("/api/triage/preview", async (CaseSubmittedIntegrationEvent evt, ITriageAgent agent, CancellationToken ct) =>
        Results.Ok(await agent.TriageAsync(evt, ct)))
    .RequireAuthorization(Roles.CivilServant)
    .WithTags("Triage")
    .WithSummary("Run the triage agent on a request and return its decision (no side effects)");

app.MapGet("/api/procedures", () => Results.Ok(ProcedureCatalog.All))
    .RequireAuthorization()
    .WithTags("Triage")
    .WithSummary("The procedure catalogue the agent classifies into");

app.MapDefaultEndpoints();

await app.RunAsync();
