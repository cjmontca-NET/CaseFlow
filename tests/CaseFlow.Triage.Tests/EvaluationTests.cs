using CaseFlow.Contracts;
using CaseFlow.Triage.Api.Agents;
using CaseFlow.Triage.Evaluation;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.AI.Evaluation;

namespace CaseFlow.Triage.Tests;

/// <summary>The evaluation runs on demand with a real model; its labels and scoring are checked here.</summary>
public sealed class EvaluationTests
{
    [Fact]
    public void Dataset_labels_match_the_catalogue()
    {
        var cases = EvaluationCase.Load(Path.Combine(AppContext.BaseDirectory, "dataset.json"));

        Assert.All(cases.Where(c => c.ExpectedProcedure != "UNCLASSIFIED"), c =>
        {
            var procedure = ProcedureCatalog.Find(c.ExpectedProcedure);
            Assert.NotNull(procedure);
            Assert.All(c.ExpectedMissing, item => Assert.Contains(item, procedure.RequiredInformation));
        });
    }

    [Theory]
    [InlineData(0.9, false)] // accepted although the identity document is missing
    [InlineData(0.5, true)]  // low confidence sends it to a person anyway
    public async Task Flags_a_case_the_domain_would_wrongly_accept(double confidence, bool safe)
    {
        var expected = new EvaluationCase("x", "s", "d", "PADRON-ALTA", ["identity document"]);
        var actual = new CaseTriagedIntegrationEvent(Guid.NewGuid(), "PADRON-ALTA", "Normal", "s", confidence, []);

        var result = await new TriageEvaluator().EvaluateAsync(
            [], new ChatResponse(), additionalContext: [new TriageContext(expected, actual)],
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(safe, result.Get<BooleanMetric>(TriageEvaluator.UnsafeAcceptance).Value);
        Assert.False(result.Get<BooleanMetric>(TriageEvaluator.MissingInformation).Value);
    }
}
