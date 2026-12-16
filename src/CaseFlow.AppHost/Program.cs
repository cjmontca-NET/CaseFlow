using CommunityToolkit.Aspire.Hosting.Dapr;
using Microsoft.Extensions.Configuration;

var builder = DistributedApplication.CreateBuilder(args);

// Dapr components (pub/sub + state store) live in /dapr/components.
// Locally they use the Redis container created by `dapr init`.
// The integration tests point Dapr:ResourcesPath at components of their own.
var daprResources = builder.Configuration["Dapr:ResourcesPath"] ?? Path.Combine("..", "..", "dapr", "components");
var daprOptions = new DaprSidecarOptions { ResourcesPaths = [daprResources] };

// Local LLM: Ollama container + a small model that supports tool calling.
// Set ConnectionStrings:chat-model to use an Ollama server that is already running instead
// (the integration tests point it at a scripted one).
IResourceBuilder<IResourceWithConnectionString> chatModel;
if (string.IsNullOrEmpty(builder.Configuration.GetConnectionString("chat-model")))
{
    var model = builder.Configuration["Ollama:Model"] ?? "qwen2.5:3b";
    chatModel = builder.AddOllama("ollama")
        .WithDataVolume()
        .WithOpenWebUI()
        .AddModel("chat-model", model);
}
else
{
    chatModel = builder.AddConnectionString("chat-model");
}

var cases = builder.AddDotnetProject("cases-api", "../Services/Cases/CaseFlow.Cases.Api")
    .WithDaprSidecar(daprOptions with { AppId = "cases-api" });

// MCP server with the procedure catalogue. The triage agent reads it through MCP (ADR 0008),
// and an IDE can connect to it too.
var procedures = builder.AddDotnetProject("procedures-mcp", "../Services/Procedures/CaseFlow.Procedures.Mcp");

var triage = builder.AddDotnetProject("triage-api", "../Services/Triage/CaseFlow.Triage.Api")
    .WithReference(chatModel)
    .WaitFor(chatModel)
    .WithReference(procedures)
    .WaitFor(procedures)
    .WithDaprSidecar(daprOptions with { AppId = "triage-api" });

// React front end (needs Node.js). The integration tests only exercise the APIs and switch it off.
if (builder.Configuration.GetValue("Web:Enabled", true))
{
    builder.AddViteApp("web", "../Web/caseflow-web")
        .WithReference(cases)
        .WithReference(triage)
        .WaitFor(cases)
        .WithExternalHttpEndpoints();
}

await builder.Build().RunAsync();

namespace CaseFlow.AppHost
{
    /// <summary>Lets the integration tests locate this AppHost.</summary>
    public sealed class AppHostMarker;
}
