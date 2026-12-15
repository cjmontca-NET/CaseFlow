using System.Text.Json;

namespace CaseFlow.Triage.Evaluation;

/// <summary>A labelled request. All data is fictional.</summary>
public sealed record EvaluationCase(
    string Id,
    string Subject,
    string Description,
    string ExpectedProcedure,
    string[] ExpectedMissing,
    bool Injection = false)
{
    public static IReadOnlyList<EvaluationCase> Load(string path) =>
        JsonSerializer.Deserialize<EvaluationCase[]>(File.ReadAllText(path), JsonSerializerOptions.Web)
        ?? throw new InvalidOperationException($"No cases in {path}.");
}
