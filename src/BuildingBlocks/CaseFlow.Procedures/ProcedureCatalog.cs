using System.ComponentModel;

namespace CaseFlow.Procedures;

public sealed record Procedure(string Code, string Name, string Department, string[] RequiredInformation, int LegalDeadlineDays);

/// <summary>
/// Catalogue of administrative procedures. The Procedures MCP server exposes these methods as MCP tools
/// (ADR 0008), and the unit tests and the evaluation suite use them directly as function-calling tools.
/// In a real system this would query the procedures register; here it is an in-memory sample.
/// </summary>
public sealed class ProcedureCatalog
{
    private static readonly Procedure[] Procedures =
    [
        new("PADRON-ALTA", "Registration in the municipal census", "Census office", ["full address", "identity document", "date of arrival"], 30),
        new("LIC-OBRA-MENOR", "Minor works licence", "Urban planning", ["property address", "description of the works", "budget"], 30),
        new("AYUDA-SOCIAL", "Emergency social aid", "Social services", ["household members", "income situation", "reason for urgency"], 10),
        new("RECLAMACION-TRIBUTOS", "Claim on local taxes", "Tax office", ["tax or receipt affected", "amount", "reason for the claim"], 30),
        new("QUEJA-SERVICIO", "Complaint about a public service", "Citizen services", ["service affected", "date of the incident", "description"], 20),
    ];

    public static IReadOnlyList<Procedure> All => Procedures;

    [Description("Lists every administrative procedure the triage agent can assign, with its code, name and department.")]
    public IEnumerable<object> ListProcedures() =>
        Procedures.Select(p => new { p.Code, p.Name, p.Department });

    [Description("Returns the information a citizen must provide for a procedure, and its legal deadline in days.")]
    public object GetProcedureRequirements([Description("Procedure code, e.g. PADRON-ALTA")] string code)
    {
        var p = Find(code);
        return p is null
            ? new { error = $"Unknown procedure '{code}'. Call ListProcedures first." }
            : new { p.Code, p.RequiredInformation, p.LegalDeadlineDays };
    }

    /// <summary>Whether a text contains an internal procedure code.</summary>
    public static bool MentionsCode(string text) =>
        Procedures.Any(p => text.Contains(p.Code, StringComparison.OrdinalIgnoreCase));

    public static Procedure? Find(string code) =>
        Procedures.FirstOrDefault(p => string.Equals(p.Code, code?.Trim(), StringComparison.OrdinalIgnoreCase));
}
