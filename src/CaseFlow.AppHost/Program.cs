using System.Security.Cryptography;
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

// Identity: Keycloak with the demo realm in ./keycloak (users citizen/citizen and officer/officer; local use only).
// Set Auth:Authority to use another OpenID Connect provider (the integration tests use a fake one).
// The port is fixed because the issuer in a token must be the address both the browser and the APIs use.
var authority = builder.Configuration["Auth:Authority"];
if (string.IsNullOrEmpty(authority))
{
    builder.AddContainer("keycloak", "quay.io/keycloak/keycloak", "26.4")
        .WithArgs("start-dev", "--import-realm")
        .WithBindMount("keycloak", "/opt/keycloak/data/import", isReadOnly: true)
        .WithHttpEndpoint(port: 8088, targetPort: 8080);
    authority = "http://localhost:8088/realms/caseflow";
}

// Dapr sends this token when it delivers an event, so nobody else can post to the event endpoints (ADR 0010).
var daprAppToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

var cases = builder.AddDotnetProject("cases-api", "../Services/Cases/CaseFlow.Cases.Api")
    .WithEnvironment("Auth__Authority", authority)
    .WithEnvironment("APP_API_TOKEN", daprAppToken)
    .WithDaprSidecar(sidecar => ConfigureSidecar(sidecar, "cases-api"));

// MCP server with the procedure catalogue. The triage agent reads it through MCP (ADR 0008),
// and an IDE can connect to it too.
var procedures = builder.AddDotnetProject("procedures-mcp", "../Services/Procedures/CaseFlow.Procedures.Mcp");

var triage = builder.AddDotnetProject("triage-api", "../Services/Triage/CaseFlow.Triage.Api")
    .WithReference(chatModel)
    .WaitFor(chatModel)
    .WithReference(procedures)
    .WaitFor(procedures)
    .WithEnvironment("Auth__Authority", authority)
    .WithEnvironment("APP_API_TOKEN", daprAppToken)
    .WithDaprSidecar(sidecar => ConfigureSidecar(sidecar, "triage-api"));

// React front end (needs Node.js). The integration tests only exercise the APIs and switch it off.
if (builder.Configuration.GetValue("Web:Enabled", true))
{
    builder.AddViteApp("web", "../Web/caseflow-web")
        .WithReference(cases)
        .WithReference(triage)
        .WaitFor(cases)
        // Fixed, because the identity provider only redirects back to registered addresses.
        .WithEndpoint("http", endpoint => endpoint.Port = 5173)
        .WithEnvironment("VITE_AUTH_AUTHORITY", authority)
        .WithExternalHttpEndpoints();
}

await builder.Build().RunAsync();

void ConfigureSidecar(IResourceBuilder<IDaprSidecarResource> sidecar, string appId)
{
    sidecar.WithOptions(daprOptions with { AppId = appId });
    // The sidecar must know the same token as its app.
    sidecar.Resource.Annotations.Add(new EnvironmentCallbackAnnotation(context =>
        context.EnvironmentVariables["APP_API_TOKEN"] = daprAppToken));
}

namespace CaseFlow.AppHost
{
    /// <summary>Lets the integration tests locate this AppHost.</summary>
    public sealed class AppHostMarker;
}
