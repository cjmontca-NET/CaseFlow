using System.Text.Json;
using CaseFlow.Contracts;
using CaseFlow.Triage.Api.Agents;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;

namespace CaseFlow.Triage.Tests;

/// <summary>
/// A real model stops calling tools when a response format is forced on the same request,
/// so the catalogue lookup and the structured output must be separate calls.
/// </summary>
public sealed class TriageAgentToolCallingTests
{
    private sealed record Call(IReadOnlyList<ChatMessage> Messages, ChatOptions? Options);

    /// <summary>Scripted model: asks for the catalogue, answers in free text, then classifies and quotes evidence.</summary>
    private sealed class ScriptedChatClient(bool reviewerAgrees = true) : IChatClient
    {
        public List<Call> Calls { get; } = [];

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            Calls.Add(new Call([.. messages], options));
            ChatMessage reply = (Calls.Count - 1) switch
            {
                0 => new(ChatRole.Assistant, JsonSerializer.Serialize(new InjectionScreening([new(1, SentenceKind.Case)]))),
                1 => new(ChatRole.Assistant, [new FunctionCallContent("call-1", nameof(ProcedureCatalog.ListProcedures))]),
                2 => new(ChatRole.Assistant, "It is a registration in the municipal census."),
                3 => new(ChatRole.Assistant, JsonSerializer.Serialize(new TriageClassification("PADRON-ALTA", "Normal", 0.9))),
                4 => new(ChatRole.Assistant, "The citizen asks to register in the census. They moved recently."),
                5 => new(ChatRole.Assistant, JsonSerializer.Serialize(new RequirementReport(
                [
                    new("full address", "calle Real 10"),
                    new("identity document", "DNI 00000000T"), // invented: not in the request
                    new("date of arrival", "")
                ]))),
                _ => new(ChatRole.Assistant, JsonSerializer.Serialize(new ReviewVerdict(reviewerAgrees, "second opinion")))
            };
            return Task.FromResult(new ChatResponse(reply));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }

    [Fact]
    public async Task Reads_the_catalogue_first_and_only_then_asks_for_structured_output()
    {
        using var chat = new ScriptedChatClient();
        var agent = new TriageAgent(chat, new ProcedureCatalog(), NullLoggerFactory.Instance);
        var request = new CaseSubmittedIntegrationEvent(Guid.NewGuid(), "EXP-2026-ABCD1234", "Alta", "Quiero empadronarme en la calle Real 10.");

        var result = await agent.TriageAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal("PADRON-ALTA", result.ProcedureCode);
        Assert.Equal(7, chat.Calls.Count);
        Assert.Equal("The citizen asks to register in the census.", result.Summary);
        Assert.Null(chat.Calls[4].Options?.ResponseFormat);
        Assert.DoesNotContain(chat.Calls[4].Messages.SelectMany(m => m.Contents), c => c is FunctionResultContent);
        Assert.Equal(["identity document", "date of arrival"], result.MissingInformation);

        Assert.All(chat.Calls.Skip(1).Take(2), call => Assert.Null(call.Options?.ResponseFormat));
        Assert.NotEmpty(chat.Calls[1].Options!.Tools!);

        var extraction = chat.Calls[3];
        Assert.IsType<ChatResponseFormatJson>(extraction.Options?.ResponseFormat);
        Assert.Empty(extraction.Options?.Tools ?? []);
        Assert.Contains(extraction.Messages.SelectMany(m => m.Contents), c => c is FunctionResultContent);
    }

    [Fact]
    public async Task The_second_reviewer_sees_the_choice_without_tools_and_can_only_send_the_case_to_a_person()
    {
        using var chat = new ScriptedChatClient(reviewerAgrees: false);
        var agent = new TriageAgent(chat, new ProcedureCatalog(), NullLoggerFactory.Instance);
        var request = new CaseSubmittedIntegrationEvent(Guid.NewGuid(), "EXP-2026-ABCD1234", "Alta", "Quiero empadronarme en la calle Real 10.");

        var result = await agent.TriageAsync(request, TestContext.Current.CancellationToken);

        var review = chat.Calls[6];
        Assert.Empty(review.Options?.Tools ?? []);
        Assert.Contains("Registration in the municipal census", string.Join('\n', review.Messages.Select(m => m.Text)));
        // The classification stays, but the confidence drops to zero so the domain rule cannot accept it.
        Assert.Equal("PADRON-ALTA", result.ProcedureCode);
        Assert.Equal(0, result.Confidence);
        Assert.StartsWith(TriageAgent.ReviewWarning, result.Summary);
    }
}
