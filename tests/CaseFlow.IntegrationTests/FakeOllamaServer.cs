using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace CaseFlow.IntegrationTests;

/// <summary>
/// A scripted stand-in for Ollama, so the whole system runs with real Dapr and real HTTP but no model.
/// It tells the triage steps apart by the JSON schema they ask for and always classifies as a census
/// registration; a description containing "[no-documents]" provides none of the requirements.
/// </summary>
internal sealed class FakeOllamaServer : IAsyncDisposable
{
    public const string NoDocuments = "[no-documents]";

    private readonly WebApplication _app;

    private FakeOllamaServer(WebApplication app, string url) => (_app, Url) = (app, url);

    public string Url { get; }

    public static async Task<FakeOllamaServer> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        var app = builder.Build();
        app.Urls.Add("http://127.0.0.1:0");

        app.MapPost("/api/chat", async (HttpRequest request) =>
        {
            var body = await JsonNode.ParseAsync(request.Body);
            var message = new { role = "assistant", content = Reply(body!) };
            // One JSON line with done=true is valid for both streaming and non-streaming calls.
            return Results.Text(
                JsonSerializer.Serialize(new { model = "fake", created_at = DateTime.UtcNow, message, done = true, done_reason = "stop" }) + "\n",
                "application/json");
        });
        app.MapFallback(() => Results.Ok(new { models = Array.Empty<object>() }));

        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        return new FakeOllamaServer(app, address);
    }

    private static string Reply(JsonNode request)
    {
        var schema = request["format"]?["properties"];
        var lastMessage = request["messages"]!.AsArray()[^1]!["content"]?.GetValue<string>() ?? string.Empty;

        if (schema?["labels"] is not null)
            return """{"labels":[]}""";

        if (schema?["agrees"] is not null)
            return """{"agrees":true,"reason":"fits"}""";

        if (schema?["procedureCode"] is not null)
            return """{"procedureCode":"PADRON-ALTA","priority":"Normal","confidence":0.95}""";

        if (schema?["checks"] is not null)
            return lastMessage.Contains(NoDocuments, StringComparison.Ordinal) ? """{"checks":[]}""" : QuoteEveryRequirement(lastMessage);

        return "The citizen asks to register in the municipal census.";
    }

    /// <summary>Claims every listed requirement, quoting words that are in every test request.</summary>
    private static string QuoteEveryRequirement(string prompt)
    {
        var checks = prompt.Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.StartsWith("- ", StringComparison.Ordinal))
            .Select(line => new { requirement = line[2..], evidence = "Calle Real 10" });
        return JsonSerializer.Serialize(new { checks });
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();
}
