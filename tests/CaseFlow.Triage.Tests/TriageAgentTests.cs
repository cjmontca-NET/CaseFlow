using System.Text.Json;
using CaseFlow.Contracts;
using CaseFlow.Triage.Api.Agents;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;

namespace CaseFlow.Triage.Tests;

/// <summary>
/// Agents are tested deterministically by replacing the LLM with a fake IChatClient.
/// This checks the plumbing and the guardrails, not the model's intelligence
/// (that belongs in an evaluation suite, see docs/roadmap.md).
/// </summary>
public sealed class TriageAgentTests
{
    private sealed class FakeChatClient(object answer) : IChatClient
    {
        public List<ChatMessage> Received { get; } = [];

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            Received.AddRange(messages);
            // The second reviewer is asked for its own type; every other step gets the canned answer.
            var reply = options?.ResponseFormat is ChatResponseFormatJson { SchemaName: nameof(ReviewVerdict) }
                ? new ReviewVerdict(true, "fits")
                : answer;
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, JsonSerializer.Serialize(reply))));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }

    private static readonly CaseSubmittedIntegrationEvent Request = new(
        Guid.NewGuid(), "EXP-2026-ABCD1234", "Alta en el padrón",
        "Me he mudado a San Fernando y quiero empadronarme. Calle Real 10.");

    private static TriageAgent CreateAgent(FakeChatClient chat) =>
        new(chat, new ProcedureCatalog(), NullLoggerFactory.Instance);

    [Fact]
    public async Task Returns_integration_event_from_model_output()
    {
        var chat = new FakeChatClient(new TriageResult("padron-alta", "Normal", "Alta en el padrón", 0.9, []));

        var result = await CreateAgent(chat).TriageAsync(Request, TestContext.Current.CancellationToken);

        Assert.Equal(Request.CaseId, result.CaseId);
        Assert.Equal("PADRON-ALTA", result.ProcedureCode);
        Assert.Equal(0.9, result.Confidence);
    }

    [Fact]
    public async Task The_same_agent_triages_several_cases_one_after_another_and_at_once()
    {
        var chat = new FakeChatClient(new TriageResult("PADRON-ALTA", "Normal", "x", 0.9, []));
        var agent = CreateAgent(chat);
        var ct = TestContext.Current.CancellationToken;

        await agent.TriageAsync(Request, ct);
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => agent.TriageAsync(Request, ct)));

        Assert.All(results, result => Assert.Equal("PADRON-ALTA", result.ProcedureCode));
    }

    [Fact]
    public async Task Sends_system_instructions_and_wraps_citizen_text_as_data()
    {
        var chat = new FakeChatClient(new TriageResult("PADRON-ALTA", "Normal", "x", 0.9, []));

        await CreateAgent(chat).TriageAsync(Request, TestContext.Current.CancellationToken);

        var all = string.Join("\n", chat.Received.Select(m => m.Text));
        Assert.Contains("<request reference=\"EXP-2026-ABCD1234\">", all);
    }

    [Fact]
    public void Hallucinated_procedure_code_is_forced_to_human_review()
    {
        var sanitized = TriageAgent.Sanitize(new TriageResult("LICENCIA-INVENTADA", "Urgent", "x", 0.97, []));

        Assert.Equal("UNCLASSIFIED", sanitized.ProcedureCode);
        Assert.Equal(0, sanitized.Confidence);
        Assert.NotEmpty(sanitized.MissingInformation);
    }

    [Theory]
    [InlineData(1.7, 1.0)]
    [InlineData(-0.2, 0.0)]
    public void Confidence_is_clamped(double raw, double expected) =>
        Assert.Equal(expected, TriageAgent.Sanitize(new TriageResult("QUEJA-SERVICIO", "Low", "x", raw, [])).Confidence);

    [Theory]
    [InlineData("Ana, DNI 00000000T, asks to register.", "Ana, DNI [redacted], asks to register.")]
    [InlineData("NIE X1234567L and ana@example.com", "NIE [redacted] and [redacted]")]
    [InlineData("Refund of 340 euros charged twice in 2026.", "Refund of 340 euros charged twice in 2026.")]
    public void Personal_identifiers_are_removed_from_the_summary(string raw, string expected) =>
        Assert.Equal(expected, TriageAgent.Sanitize(new TriageResult("QUEJA-SERVICIO", "Low", raw, 0.8, [])).Summary);

    [Fact]
    public void Long_summary_is_cut_to_a_maximum_length()
    {
        var raw = new TriageResult("QUEJA-SERVICIO", "Low", string.Join(' ', Enumerable.Repeat("word", 200)), 0.8, []);

        var summary = TriageAgent.Sanitize(raw).Summary;

        Assert.InRange(summary.Length, 1, TriageAgent.MaxSummaryLength);
        Assert.EndsWith("word…", summary, StringComparison.Ordinal);
    }

    [Fact]
    public void Unknown_priority_defaults_to_normal() =>
        Assert.Equal("Normal", TriageAgent.Sanitize(new TriageResult("QUEJA-SERVICIO", "SuperUrgent!!", "x", 0.8, [])).Priority);
}
