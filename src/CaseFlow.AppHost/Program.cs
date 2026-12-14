using CommunityToolkit.Aspire.Hosting.Dapr;

var builder = DistributedApplication.CreateBuilder(args);

// Dapr components (pub/sub + state store) live in /dapr/components.
// Locally they use the Redis container created by `dapr init`.
var daprOptions = new DaprSidecarOptions { ResourcesPaths = [Path.Combine("..", "..", "dapr", "components")] };

// Local LLM: Ollama container + a small model that supports tool calling.
var model = builder.Configuration["Ollama:Model"] ?? "qwen2.5:3b";
var ollama = builder.AddOllama("ollama")
    .WithDataVolume()
    .WithOpenWebUI();
var chatModel = ollama.AddModel("chat-model", model);

var cases = builder.AddDotnetProject("cases-api", "../Services/Cases/CaseFlow.Cases.Api")
    .WithDaprSidecar(daprOptions with { AppId = "cases-api" });

builder.AddDotnetProject("triage-api", "../Services/Triage/CaseFlow.Triage.Api")
    .WithReference(chatModel)
    .WaitFor(chatModel)
    .WithDaprSidecar(daprOptions with { AppId = "triage-api" });

await builder.Build().RunAsync();
