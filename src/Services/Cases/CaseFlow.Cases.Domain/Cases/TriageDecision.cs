using CaseFlow.Cases.Domain.Common;

namespace CaseFlow.Cases.Domain.Cases;

/// <summary>Value object with the outcome of an automatic (AI) or manual triage.</summary>
public sealed record TriageDecision
{
    public TriageDecision(string procedureCode, CasePriority priority, string summary, double confidence, IReadOnlyList<string>? missingInformation = null)
    {
        if (string.IsNullOrWhiteSpace(procedureCode))
            throw new DomainException("A triage decision needs a procedure code.");
        if (confidence is < 0 or > 1)
            throw new DomainException("Confidence must be between 0 and 1.");

        ProcedureCode = procedureCode.Trim().ToUpperInvariant();
        Priority = priority;
        Summary = summary?.Trim() ?? string.Empty;
        Confidence = confidence;
        MissingInformation = missingInformation ?? [];
    }

    public string ProcedureCode { get; }
    public CasePriority Priority { get; }
    public string Summary { get; }
    public double Confidence { get; }
    public IReadOnlyList<string> MissingInformation { get; }
}
