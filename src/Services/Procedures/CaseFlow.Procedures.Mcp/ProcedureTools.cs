using System.ComponentModel;
using ModelContextProtocol.Server;

namespace CaseFlow.Procedures.Mcp;

/// <summary>
/// The procedure catalogue as MCP tools. Any MCP client can use them: the Triage agent, or an IDE.
/// The names match the function-calling tools the agent was first given in-process.
/// </summary>
[McpServerToolType]
public sealed class ProcedureTools(ProcedureCatalog catalog)
{
    [McpServerTool(Name = nameof(ProcedureCatalog.ListProcedures), ReadOnly = true)]
    [Description("Lists every administrative procedure the triage agent can assign, with its code, name and department.")]
    public IEnumerable<object> ListProcedures() => catalog.ListProcedures();

    [McpServerTool(Name = nameof(ProcedureCatalog.GetProcedureRequirements), ReadOnly = true)]
    [Description("Returns the information a citizen must provide for a procedure, and its legal deadline in days.")]
    public object GetProcedureRequirements([Description("Procedure code, e.g. PADRON-ALTA")] string code) =>
        catalog.GetProcedureRequirements(code);
}
