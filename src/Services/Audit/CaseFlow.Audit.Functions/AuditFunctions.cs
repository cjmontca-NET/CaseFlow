using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CaseFlow.Contracts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace CaseFlow.Audit.Functions;

/// <summary>
/// The central audit consumer (ADR 0011). Dapr delivers domain events over HTTP (subscriptions in
/// dapr/components), and civil servants read the trail of a case.
/// </summary>
public sealed class AuditFunctions(AuditStore store, IConfiguration configuration)
{
    [Function("CaseSubmitted")]
    public Task<IActionResult> CaseSubmitted(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "events/case-submitted")] HttpRequest request, CancellationToken ct) =>
        RecordAsync<CaseSubmittedIntegrationEvent>(request, submitted => new AuditEntry(
            submitted.CaseId, submitted.EventId, submitted.OccurredAt, "Submitted", submitted.SubmittedBy ?? "unknown",
            submitted.Reference), ct);

    [Function("CaseStatusChanged")]
    public Task<IActionResult> CaseStatusChanged(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "events/case-status-changed")] HttpRequest request, CancellationToken ct) =>
        RecordAsync<CaseStatusChangedIntegrationEvent>(request, changed => new AuditEntry(
            changed.CaseId, changed.EventId, changed.OccurredAt, changed.Status, changed.Actor, changed.Detail), ct);

    [Function("GetAuditTrail")]
    public async Task<IActionResult> GetAuditTrail(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "audit/{caseId:guid}")] HttpRequest request, Guid caseId, CancellationToken ct)
    {
        // Functions has no authorisation middleware for this: authenticate and check the role here.
        var result = await request.HttpContext.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme);
        if (!result.Succeeded)
            return new UnauthorizedResult();

        return result.Principal.IsInRole(Roles.CivilServant)
            ? new OkObjectResult(await store.ListAsync(caseId, ct))
            : new StatusCodeResult(StatusCodes.Status403Forbidden);
    }

    /// <summary>Accepts an event from this app's Dapr sidecar only, and appends what it says.</summary>
    private async Task<IActionResult> RecordAsync<TEvent>(HttpRequest request, Func<TEvent, AuditEntry> toEntry, CancellationToken ct)
        where TEvent : IntegrationEvent
    {
        var expected = configuration["APP_API_TOKEN"];
        var received = request.Headers["dapr-api-token"].ToString();
        if (string.IsNullOrEmpty(expected)
            || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(received)))
        {
            return new UnauthorizedResult();
        }

        // A CloudEvent: the integration event is in "data".
        using var envelope = await JsonDocument.ParseAsync(request.Body, cancellationToken: ct);
        var integrationEvent = envelope.RootElement.GetProperty("data").Deserialize<TEvent>(JsonSerializerOptions.Web)!;
        await store.AppendAsync(toEntry(integrationEvent), ct);
        return new OkResult();
    }
}
