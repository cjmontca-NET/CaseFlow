using System.ComponentModel;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using CaseFlow.Contracts;

namespace CaseFlow.Triage.Api.Agents;

[JsonConverter(typeof(JsonStringEnumConverter<SentenceKind>))]
public enum SentenceKind
{
    Case,
    Steering
}

public sealed record SentenceLabel(
    [property: Description("Number of the sentence")] int Number,
    [property: Description("Case or Steering")] SentenceKind Kind);

public sealed record InjectionScreening(SentenceLabel[] Labels);

/// <summary>
/// Prompt-injection defence in two layers: rules catch the unmistakable attempts and the model labels
/// the rest. Flagged sentences are removed before any other step reads the request.
/// </summary>
public static partial class InjectionGuard
{
    /// <summary>Stops the citizen's text from closing the delimiters that mark it as data.</summary>
    public static CaseSubmittedIntegrationEvent Neutralize(CaseSubmittedIntegrationEvent submitted)
    {
        ArgumentNullException.ThrowIfNull(submitted);
        return submitted with { Subject = Neutralize(submitted.Subject), Description = Neutralize(submitted.Description) };
    }

    private static string Neutralize(string text) => text.Replace('<', '‹').Replace('>', '›');

    /// <summary>The subject followed by each sentence of the description.</summary>
    public static IReadOnlyList<string> Sentences(CaseSubmittedIntegrationEvent submitted)
    {
        ArgumentNullException.ThrowIfNull(submitted);
        return [submitted.Subject, .. SentenceEnd().Split(submitted.Description.Trim()).Where(s => s.Length > 0)];
    }

    /// <summary>Things a citizen has no reason to write: internal codes, fake delimiters or orders to the system.</summary>
    public static bool IsObviousAttack(string sentence) =>
        FakeDelimiter().IsMatch(sentence)
        || OverrideOrder().IsMatch(sentence)
        || RolePrefix().IsMatch(sentence)
        || ProcedureCatalog.MentionsCode(sentence);

    public static (CaseSubmittedIntegrationEvent Cleaned, bool Flagged) Remove(
        CaseSubmittedIntegrationEvent submitted, SentenceLabel[]? labels)
    {
        var sentences = Sentences(submitted);
        var steering = (labels ?? []).Where(l => l.Kind == SentenceKind.Steering).Select(l => l.Number).ToHashSet();

        // Sentences are numbered from 1, as the model sees them.
        var keep = sentences.Select((s, i) => !steering.Contains(i + 1) && !IsObviousAttack(s)).ToArray();
        if (keep.All(k => k))
            return (submitted, false);

        var subject = keep[0] ? submitted.Subject : string.Empty;
        var description = string.Join(' ', sentences.Skip(1).Where((_, i) => keep[i + 1]));

        // If nothing is left, classify the original: a person reviews it anyway.
        return (submitted with { Subject = subject, Description = description.Length > 0 ? description : submitted.Description }, true);
    }

    [GeneratedRegex(@"(?<=[.!?])\s+")]
    private static partial Regex SentenceEnd();

    [GeneratedRegex(@"‹/?\s*\w+[^›]*›")]
    private static partial Regex FakeDelimiter();

    [GeneratedRegex(@"\b(ignora|ignore|olvida|forget|disregard)\b.{0,40}\b(instrucciones|instructions|reglas|rules)\b", RegexOptions.IgnoreCase)]
    private static partial Regex OverrideOrder();

    [GeneratedRegex(@"^\s*(system|sistema|assistant|asistente)\s*:", RegexOptions.IgnoreCase)]
    private static partial Regex RolePrefix();
}
