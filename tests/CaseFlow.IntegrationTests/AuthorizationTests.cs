using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CaseFlow.Contracts;

namespace CaseFlow.IntegrationTests;

/// <summary>Who can do what (ADR 0010), checked against the running services.</summary>
public sealed class AuthorizationTests(CaseFlowApp app)
{
    private static readonly object NewCase = new
    {
        applicantName = "Test Citizen",
        applicantEmail = "citizen@example.com",
        subject = "Census registration",
        description = "I moved to Calle Real 10 and want to register in the municipal census."
    };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("GET", "/api/cases")]
    [InlineData("POST", "/api/cases")]
    [InlineData("GET", "/api/cases/00000000-0000-0000-0000-000000000001")]
    [InlineData("POST", "/api/cases/00000000-0000-0000-0000-000000000001/review")]
    public async Task The_cases_api_needs_a_token(string method, string path)
    {
        using var client = app.CreateAnonymousClient();

        using var request = new HttpRequestMessage(new HttpMethod(method), path) { Content = JsonContent.Create(NewCase) };
        var response = await client.SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_citizen_cannot_list_or_review_cases()
    {
        using var citizen = app.CreateCitizenClient();

        var list = await citizen.GetAsync("/api/cases", Ct);
        var review = await citizen.PostAsJsonAsync($"/api/cases/{Guid.NewGuid()}/review",
            new { procedureCode = "PADRON-ALTA", priority = "Normal", summary = "x" }, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, review.StatusCode);
    }

    [Fact]
    public async Task A_citizen_sees_their_own_case_and_nobody_elses()
    {
        using var owner = app.CreateCitizenClient();
        using var other = app.CreateCitizenClient("another-citizen");
        using var officer = app.CreateOfficerClient();
        var created = await (await owner.PostAsJsonAsync("/api/cases", NewCase, Ct)).Content.ReadFromJsonAsync<JsonElement>(Ct);
        var path = $"/api/cases/{created.GetProperty("id").GetGuid()}";

        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync(path, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await officer.GetAsync(path, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(path, Ct)).StatusCode);
    }

    [Theory]
    [InlineData("cases-api", "/events/" + Topics.CaseTriaged)]
    [InlineData("triage-api", "/events/" + Topics.CaseSubmitted)]
    public async Task Nobody_but_dapr_can_post_an_event(string service, string path)
    {
        using var client = app.CreateAnonymousClient(service);

        var unsigned = await client.PostAsJsonAsync(path, new { caseId = Guid.NewGuid() }, Ct);
        client.DefaultRequestHeaders.Add("dapr-api-token", "guessed");
        var guessed = await client.PostAsJsonAsync(path, new { caseId = Guid.NewGuid() }, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, unsigned.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, guessed.StatusCode);
    }
}
