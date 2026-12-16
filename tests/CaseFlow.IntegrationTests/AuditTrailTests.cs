using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace CaseFlow.IntegrationTests;

/// <summary>The central audit consumer (ADR 0011): outbox, Dapr subscriptions, Azure Function and Table Storage.</summary>
public sealed class AuditTrailTests(CaseFlowApp app)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_life_of_a_case_is_recorded_with_who_did_each_thing()
    {
        using var citizen = app.CreateCitizenClient();
        using var officer = app.CreateOfficerClient();
        using var audit = app.CreateAuditClient("civil-servant");
        var response = await citizen.PostAsJsonAsync("/api/cases", new
        {
            applicantName = "Test Citizen",
            applicantEmail = "citizen@example.com",
            subject = "Census registration",
            description = $"I moved to Calle Real 10 and want to register. {FakeOllamaServer.NoDocuments}"
        }, Ct);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();

        await WaitForAsync(audit, id, entries: 2);
        (await officer.PostAsJsonAsync($"/api/cases/{id}/review",
            new { procedureCode = "PADRON-ALTA", priority = "Normal", summary = "Census registration" }, Ct)).EnsureSuccessStatusCode();
        var trail = await WaitForAsync(audit, id, entries: 3);

        Assert.Equal(
            [("Submitted", "id-of-citizen"), ("PendingHumanReview", "ai-agent"), ("Triaged", "officer")],
            trail.Select(e => (e.GetProperty("action").GetString()!, e.GetProperty("actor").GetString()!)));
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("citizen", HttpStatusCode.Forbidden)]
    public async Task Only_civil_servants_read_the_trail(string? role, HttpStatusCode expected)
    {
        using var client = app.CreateAuditClient(role);

        var response = await client.GetAsync($"/audit/{Guid.NewGuid()}", Ct);

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData("/events/case-submitted")]
    [InlineData("/events/case-status-changed")]
    public async Task Nobody_but_dapr_can_write_to_the_trail(string path)
    {
        using var client = app.CreateAuditClient("civil-servant");

        var response = await client.PostAsJsonAsync(path, new { data = new { caseId = Guid.NewGuid() } }, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    /// <summary>Events arrive asynchronously: poll until the trail has the expected number of entries.</summary>
    private static async Task<List<JsonElement>> WaitForAsync(HttpClient audit, Guid id, int entries)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));

        while (true)
        {
            var trail = (await audit.GetFromJsonAsync<JsonElement>($"/audit/{id}", timeout.Token)).EnumerateArray().ToList();
            if (trail.Count >= entries)
                return trail;
            await Task.Delay(TimeSpan.FromMilliseconds(200), timeout.Token);
        }
    }
}
