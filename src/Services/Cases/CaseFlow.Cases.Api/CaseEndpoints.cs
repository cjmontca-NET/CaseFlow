using CaseFlow.Cases.Application;
using CaseFlow.Cases.Domain.Cases;
using CaseFlow.Contracts;
using Dapr;
using System.Security.Claims;
using Microsoft.Extensions.Hosting;

namespace CaseFlow.Cases.Api;

public static class CaseEndpoints
{
    public static IEndpointRouteBuilder MapCaseEndpoints(this IEndpointRouteBuilder app)
    {
        var cases = app.MapGroup("/api/cases").WithTags("Cases").RequireAuthorization();

        cases.MapPost("/", async (SubmitCaseCommand cmd, ClaimsPrincipal user, CaseService service, CancellationToken ct) =>
            {
                var created = await service.SubmitAsync(cmd, user.Subject(), ct);
                return TypedResults.Created($"/api/cases/{created.Id}", created);
            })
            .RequireAuthorization(Roles.Citizen)
            .WithSummary("Submit a new citizen request");

        cases.MapGet("/", async (CaseStatus? status, CaseService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListAsync(status, ct)))
            .RequireAuthorization(Roles.CivilServant)
            .WithSummary("List cases, newest first, optionally filtered by status");

        cases.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal user, CaseService service, CancellationToken ct) =>
                // Someone else's case is "not found", not "forbidden": its existence is not revealed either.
                await service.GetAsync(id, ct) is { } c && (user.IsInRole(Roles.CivilServant) || c.SubmittedBy == user.Subject())
                    ? Results.Ok(c)
                    : Results.NotFound())
            .WithSummary("Get a case with its triage and status history (civil servants, or the citizen who submitted it)");

        cases.MapPost("/{id:guid}/review", async (Guid id, ReviewCaseCommand cmd, ClaimsPrincipal user, CaseService service, CancellationToken ct) =>
                await service.ReviewAsync(id, cmd, user.Identity?.Name ?? user.Subject(), ct) is { } c ? Results.Ok(c) : Results.NotFound())
            .RequireAuthorization(Roles.CivilServant)
            .WithSummary("Human-in-the-loop: a civil servant confirms or corrects the AI triage");

        // Dapr pub/sub subscription (declared programmatically, exposed via /dapr/subscribe)
        app.MapPost("/events/case-triaged", async (CaseTriagedIntegrationEvent evt, CaseService service, CancellationToken ct) =>
            {
                await service.HandleTriagedAsync(evt, ct);
                return Results.Ok();
            })
            .WithTopic(Topics.PubSubName, Topics.CaseTriaged)
            .RequireDaprApiToken()
            .ExcludeFromDescription();

        return app;
    }
}
