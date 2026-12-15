using System.ComponentModel;
using CaseFlow.Contracts;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;

namespace CaseFlow.Triage.Api.Agents;

/// <summary>The second reviewer's opinion on the classification.</summary>
public sealed record ReviewVerdict(
    [property: Description("True if the procedure fits the request, false if it is clearly wrong")] bool Agrees,
    [property: Description("One short reason")] string Reason);

/// <summary>The agents the workflow steps use. Each one has its own instructions and tools.</summary>
internal sealed record TriageAgents(
    AIAgent Screener, AIAgent Classifier, AIAgent Extractor, AIAgent Summarizer, AIAgent Verifier, AIAgent Reviewer);

/// <summary>What travels along the workflow: the request, plus what each step has found out so far.</summary>
internal sealed record TriageDraft(
    CaseSubmittedIntegrationEvent Original,
    CaseSubmittedIntegrationEvent Request,
    bool Flagged,
    TriageClassification? Classification = null,
    string Summary = "",
    string[]? MissingInformation = null,
    bool ReviewerDisagrees = false);

/// <summary>
/// The triage as a graph of executors (ADR 0007):
/// <c>Screen → Classify → Extract → (Review) → Decide</c>.
/// Review is skipped when the request was flagged or the procedure is unknown: those go to a person anyway.
/// The agents only propose; <see cref="DecideExecutor"/> applies the guardrails, and the domain rule in
/// <c>Case.ApplyAutomaticTriage</c> is still the final gate.
/// </summary>
internal static class TriageWorkflow
{
    public static Workflow Build(TriageAgents agents)
    {
        var screen = new ScreenExecutor(agents);
        var classify = new ClassifyExecutor(agents);
        var extract = new ExtractExecutor(agents);
        var review = new ReviewExecutor(agents);
        var decide = new DecideExecutor();

        return new WorkflowBuilder(screen)
            .WithName("CaseTriage")
            .AddEdge(screen, classify)
            .AddEdge(classify, extract)
            .AddEdge<TriageDraft>(extract, decide, NeedsNoReview)
            .AddEdge<TriageDraft>(extract, review, draft => !NeedsNoReview(draft))
            .AddEdge(review, decide)
            .WithOutputFrom(decide)
            .Build();
    }

    private static bool NeedsNoReview(TriageDraft? draft) =>
        draft is { Flagged: true } || ProcedureCatalog.Find(draft!.Classification!.ProcedureCode) is null;

    public static string WrapRequest(CaseSubmittedIntegrationEvent request) => $"""
        <request>
        <subject>{request.Subject}</subject>
        <description>{request.Description}</description>
        </request>
        """;
}

/// <summary>Drops text that tries to steer the assistant, so the following steps never read it.</summary>
internal sealed class ScreenExecutor(TriageAgents agents) : Executor<CaseSubmittedIntegrationEvent, TriageDraft>("Screen")
{
    public override async ValueTask<TriageDraft> HandleAsync(
        CaseSubmittedIntegrationEvent submitted, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        var safe = InjectionGuard.Neutralize(submitted);
        var numbered = string.Join('\n', InjectionGuard.Sentences(safe).Select((sentence, i) => $"{i + 1}. {sentence}"));
        var screening = await agents.Screener.RunAsync<InjectionScreening>(numbered, cancellationToken: cancellationToken);
        var (request, flagged) = InjectionGuard.Remove(safe, screening.Result.Labels);
        return new TriageDraft(submitted, request, flagged);
    }
}

/// <summary>Picks the procedure: reasoning with the catalogue tools, then a typed classification (ADR 0003).</summary>
internal sealed class ClassifyExecutor(TriageAgents agents) : Executor<TriageDraft, TriageDraft>("Classify")
{
    public override async ValueTask<TriageDraft> HandleAsync(
        TriageDraft draft, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        var prompt = $"""
            Classify this request.
            <request reference="{draft.Original.Reference}">
            <subject>{draft.Request.Subject}</subject>
            <description>{draft.Request.Description}</description>
            </request>
            """;

        // Free-text reasoning with tools. A response format here would suppress the tool calls.
        var assessment = await agents.Classifier.RunAsync(prompt, cancellationToken: cancellationToken);

        // Structured output over the same conversation, without tools.
        ChatMessage[] conversation =
        [
            new(ChatRole.User, prompt),
            .. assessment.Messages,
            new(ChatRole.User, "Return the triage result for the request above.")
        ];
        var response = await agents.Extractor.RunAsync<TriageClassification>(conversation, cancellationToken: cancellationToken);
        return draft with { Classification = response.Result };
    }
}

/// <summary>Writes the summary from the request alone and decides what is missing from verified quotes.</summary>
internal sealed class ExtractExecutor(TriageAgents agents) : Executor<TriageDraft, TriageDraft>("Extract")
{
    public override async ValueTask<TriageDraft> HandleAsync(
        TriageDraft draft, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        // The summary only sees the request, so tool results and requirements cannot leak into it.
        var summary = await agents.Summarizer.RunAsync(TriageWorkflow.WrapRequest(draft.Request), cancellationToken: cancellationToken);
        var missing = await FindMissingAsync(draft, cancellationToken);
        return draft with { Summary = summary.Text, MissingInformation = missing };
    }

    private async Task<string[]> FindMissingAsync(TriageDraft draft, CancellationToken ct)
    {
        // Unknown code: nothing to check, the guardrails send the case to human review.
        if (ProcedureCatalog.Find(draft.Classification!.ProcedureCode) is not { } procedure)
            return [];

        var prompt = $"""
            Requirements:
            - {string.Join("\n- ", procedure.RequiredInformation)}
            {TriageWorkflow.WrapRequest(draft.Request)}
            """;

        var response = await agents.Verifier.RunAsync<RequirementReport>(prompt, cancellationToken: ct);
        return RequirementVerification.FindMissing(
            procedure.RequiredInformation, response.Result.Checks, $"{draft.Request.Subject}\n{draft.Request.Description}");
    }
}

/// <summary>A second agent, with no tools, checks the choice. It can only make the case go to a person.</summary>
internal sealed class ReviewExecutor(TriageAgents agents) : Executor<TriageDraft, TriageDraft>("Review")
{
    public override async ValueTask<TriageDraft> HandleAsync(
        TriageDraft draft, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        var procedure = ProcedureCatalog.Find(draft.Classification!.ProcedureCode)!;
        var prompt = $"""
            Procedure chosen: {procedure.Name} ({procedure.Department})
            {TriageWorkflow.WrapRequest(draft.Request)}
            """;

        var verdict = await agents.Reviewer.RunAsync<ReviewVerdict>(prompt, cancellationToken: cancellationToken);
        return draft with { ReviewerDisagrees = !verdict.Result.Agrees };
    }
}

/// <summary>Applies the guardrails to what the agents proposed and produces the integration event.</summary>
[YieldsOutput(typeof(CaseTriagedIntegrationEvent))]
internal sealed class DecideExecutor() : Executor<TriageDraft>("Decide")
{
    public override async ValueTask HandleAsync(
        TriageDraft draft, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        var classification = draft.Classification!;
        var result = TriageAgent.Sanitize(new TriageResult(
            classification.ProcedureCode, classification.Priority, draft.Summary, classification.Confidence,
            draft.MissingInformation ?? []));

        // Whatever the model thinks, an attempt to steer it, or a second reviewer who disagrees, means a person decides.
        if (draft.Flagged)
            result = result with { Confidence = 0, Summary = $"{TriageAgent.InjectionWarning} {result.Summary}" };
        else if (draft.ReviewerDisagrees)
            result = result with { Confidence = 0, Summary = $"{TriageAgent.ReviewWarning} {result.Summary}" };

        await context.YieldOutputAsync(
            new CaseTriagedIntegrationEvent(
                draft.Original.CaseId, result.ProcedureCode, result.Priority, result.Summary, result.Confidence, result.MissingInformation),
            cancellationToken);
    }
}
