namespace CaseFlow.Procedures.Mcp;

public static class ProceduresMcpServer
{
    /// <summary>Path of the streamable HTTP endpoint.</summary>
    public const string Path = "/mcp";

    /// <summary>Builds the server. A function so the tests can start it on a free port.</summary>
    public static WebApplication Create(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.AddServiceDefaults();
        builder.Services.AddSingleton<ProcedureCatalog>();
        builder.Services
            .AddMcpServer()
            // Stateless: the catalogue is read-only, so no sessions and no server-to-client stream are needed.
            .WithHttpTransport(options => options.Stateless = true)
            .WithTools<ProcedureTools>();

        var app = builder.Build();
        app.MapMcp(Path);
        app.MapDefaultEndpoints();
        return app;
    }
}
