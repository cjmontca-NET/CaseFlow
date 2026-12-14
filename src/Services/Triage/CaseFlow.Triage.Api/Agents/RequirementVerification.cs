using System.ComponentModel;

namespace CaseFlow.Triage.Api.Agents;

public sealed record RequirementCheck(
    [property: Description("Requirement, copied exactly from the list")] string Requirement,
    [property: Description("Exact words of the request that provide it, or empty if the request does not provide it")] string Evidence);

public sealed record RequirementReport(RequirementCheck[] Checks);

/// <summary>
/// Decides what is missing in code rather than trusting the model: a requirement counts as provided
/// only if the model can quote words that really appear in the citizen's request.
/// </summary>
public static class RequirementVerification
{
    public static string[] FindMissing(IEnumerable<string> required, RequirementCheck[]? checks, string requestText)
    {
        ArgumentNullException.ThrowIfNull(required);
        var text = Normalize(requestText);

        return
        [
            .. required.Where(requirement => !(checks ?? []).Any(check =>
                string.Equals(check.Requirement?.Trim(), requirement, StringComparison.OrdinalIgnoreCase)
                && Normalize(check.Evidence) is { Length: > 2 } quote
                && text.Contains(quote, StringComparison.Ordinal)))
        ];
    }

    private static string Normalize(string? value) =>
        string.Join(' ', (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .Trim('"', '\'', '«', '»', '.', ',', ' ')
            .ToUpperInvariant();
}
