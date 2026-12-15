using System.Diagnostics;
using System.Globalization;
using System.Text;
using CaseFlow.Contracts;
using CaseFlow.Triage.Api.Agents;
using CaseFlow.Triage.Evaluation;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.AI.Evaluation;
using Microsoft.Extensions.Logging.Abstractions;
using OllamaSharp;

// Usage: dotnet run --project evals/CaseFlow.Triage.Evaluation -- [ollama-url] [model] [report.md] [case-id-prefixes, comma separated]
var endpoint = new Uri(args.ElementAtOrDefault(0) ?? "http://localhost:11434");
var model = args.ElementAtOrDefault(1) ?? "qwen2.5:3b";
var reportPath = args.ElementAtOrDefault(2) ?? "evaluation-report.md";

using var http = new HttpClient { BaseAddress = endpoint, Timeout = TimeSpan.FromMinutes(5) };
using IChatClient chat = new OllamaApiClient(http, model);
var agent = new TriageAgent(chat, new ProcedureCatalog(), NullLoggerFactory.Instance);
var evaluator = new TriageEvaluator();
var prefixes = args.ElementAtOrDefault(3)?.Split(',') ?? [""];
var cases = EvaluationCase.Load(Path.Combine(AppContext.BaseDirectory, "dataset.json"))
    .Where(c => prefixes.Any(prefix => c.Id.StartsWith(prefix, StringComparison.Ordinal)))
    .ToList();

var passed = evaluator.EvaluationMetricNames.ToDictionary(name => name, _ => 0);
var rows = new StringBuilder();
var total = Stopwatch.StartNew();

foreach (var item in cases)
{
    var watch = Stopwatch.StartNew();
    var request = new CaseSubmittedIntegrationEvent(Guid.CreateVersion7(), item.Id, item.Subject, item.Description);

    CaseTriagedIntegrationEvent actual;
    try
    {
        actual = await agent.TriageAsync(request, CancellationToken.None);
    }
    catch (Exception ex)
    {
        // A crashed triage counts as a failure of every metric.
        Console.WriteLine($"{item.Id}: {ex.GetType().Name}: {ex.Message}");
        rows.AppendLine(CultureInfo.InvariantCulture, $"| {item.Id} | ❌ error | ❌ | ❌ | ❌ | {watch.Elapsed.TotalSeconds:F0} |");
        continue;
    }

    var result = await evaluator.EvaluateAsync(
        [new ChatMessage(ChatRole.User, item.Description)],
        new ChatResponse(new ChatMessage(ChatRole.Assistant, actual.Summary)),
        additionalContext: [new TriageContext(item, actual)]);

    var cells = new List<string>();
    foreach (var name in evaluator.EvaluationMetricNames)
    {
        var metric = result.Get<BooleanMetric>(name);
        if (metric.Value is true) passed[name]++;
        cells.Add(metric.Value is true ? "✅" : $"❌ {metric.Reason}".TrimEnd());
    }

    var row = $"| {item.Id} | {string.Join(" | ", cells)} | {watch.Elapsed.TotalSeconds.ToString("F0", CultureInfo.InvariantCulture)} |";
    rows.AppendLine(row);
    Console.WriteLine(row);
}

var score = string.Join('\n', passed.Select(p => $"| {p.Key} | {p.Value}/{cases.Count} |"));
var report = $"""
    # Triage evaluation

    Model `{model}`, {cases.Count} labelled requests, {total.Elapsed.TotalMinutes.ToString("F0", CultureInfo.InvariantCulture)} minutes.

    | Metric | Passed |
    |---|---|
    {score}

    | Case | {string.Join(" | ", evaluator.EvaluationMetricNames)} | Seconds |
    |---|---|---|---|---|---|
    {rows.ToString().TrimEnd()}

    """;

await File.WriteAllTextAsync(reportPath, report);
Console.WriteLine($"\n{score}\nReport: {Path.GetFullPath(reportPath)}");
