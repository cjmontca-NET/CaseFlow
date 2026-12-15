using CaseFlow.Cases.Application;
using CaseFlow.Cases.Domain.Cases;
using CaseFlow.Contracts;
using Dapr;

namespace CaseFlow.Cases.Api;

public static class CaseEndpoints
{
    public static IEndpointRouteBuilder MapCaseEndpoints(this IEndpointRouteBuilder app)
    {
        var cases = app.MapGroup("/api/cases").WithTags("Cases");

        cases.MapPost("/", async (SubmitCaseCommand cmd, CaseService service, CancellationToken ct) =>
            {
                var created = await service.SubmitAsync(cmd, ct);
                return TypedResults.Created($"/api/cases/{created.Id}", created);
            })
            .WithSummary("Submit a new citizen request");

        cases.MapGet("/", async (CaseStatus? status, CaseService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListAsync(status, ct)))
            .WithSummary("List cases, newest first, optionally filtered by status");

        cases.MapGet("/{id:guid}", async (Guid id, CaseService service, CancellationToken ct) =>
                await service.GetAsync(id, ct) is { } c ? Results.Ok(c) : Results.NotFound())
            .WithSummary("Get a case with its triage and status history");

        cases.MapPost("/{id:guid}/review", async (Guid id, ReviewCaseCommand cmd, CaseService service, CancellationToken ct) =>
                await service.ReviewAsync(id, cmd, ct) is { } c ? Results.Ok(c) : Results.NotFound())
            .WithSummary("Human-in-the-loop: a civil servant confirms or corrects the AI triage");

        // Dapr pub/sub subscription (declared programmatically, exposed via /dapr/subscribe)
        app.MapPost("/events/case-triaged", async (CaseTriagedIntegrationEvent evt, CaseService service, CancellationToken ct) =>
            {
                await service.HandleTriagedAsync(evt, ct);
                return Results.Ok();
            })
            .WithTopic(Topics.PubSubName, Topics.CaseTriaged)
            .ExcludeFromDescription();

        return app;
    }
}
