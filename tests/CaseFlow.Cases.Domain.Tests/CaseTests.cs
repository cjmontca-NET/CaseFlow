using CaseFlow.Cases.Domain.Cases;
using CaseFlow.Cases.Domain.Common;

namespace CaseFlow.Cases.Domain.Tests;

public sealed class CaseTests
{
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static readonly TimeProvider Clock = new FixedClock(new DateTimeOffset(2026, 12, 11, 10, 0, 0, TimeSpan.Zero));

    private static Case NewCase() => Case.Submit("user-1",
        "Ana García", "ana@example.com", "Alta en el padrón",
        "Me he mudado a San Fernando y quiero empadronarme en mi nueva vivienda.", Clock);

    private static TriageDecision Decision(double confidence, params string[] missing) =>
        new("padron-alta", CasePriority.Normal, "Solicitud de alta en el padrón", confidence, missing);

    [Fact]
    public void Submit_creates_case_with_reference_and_raises_event()
    {
        var c = NewCase();

        Assert.Equal(CaseStatus.Submitted, c.Status);
        Assert.StartsWith("EXP-2026-", c.Reference);
        Assert.IsType<CaseSubmitted>(Assert.Single(c.DomainEvents));
    }

    [Theory]
    [InlineData("", "ana@example.com", "Subject", "A long enough description here")]
    [InlineData("Ana", "not-an-email", "Subject", "A long enough description here")]
    [InlineData("Ana", "ana@example.com", "Subject", "too short")]
    public void Submit_rejects_invalid_input(string name, string email, string subject, string description) =>
        Assert.Throws<DomainException>(() => Case.Submit("user-1", name, email, subject, description, Clock));

    [Fact]
    public void High_confidence_triage_is_accepted_automatically()
    {
        var c = NewCase();

        c.ApplyAutomaticTriage(Decision(0.92), confidenceThreshold: 0.8, Clock);

        Assert.Equal(CaseStatus.Triaged, c.Status);
        Assert.Equal("PADRON-ALTA", c.Triage!.ProcedureCode);
        Assert.False(c.TriagedByHuman);
    }

    [Fact]
    public void Low_confidence_triage_goes_to_human_review()
    {
        var c = NewCase();

        c.ApplyAutomaticTriage(Decision(0.55), 0.8, Clock);

        Assert.Equal(CaseStatus.PendingHumanReview, c.Status);
    }

    [Fact]
    public void Missing_information_forces_human_review_even_with_high_confidence()
    {
        var c = NewCase();

        c.ApplyAutomaticTriage(Decision(0.99, "date of arrival"), 0.8, Clock);

        Assert.Equal(CaseStatus.PendingHumanReview, c.Status);
    }

    [Fact]
    public void Human_review_completes_triage()
    {
        var c = NewCase();
        c.ApplyAutomaticTriage(Decision(0.4), 0.8, Clock);

        c.CompleteHumanReview(Decision(1.0), "funcionario.01", Clock);

        Assert.Equal(CaseStatus.Triaged, c.Status);
        Assert.True(c.TriagedByHuman);
        Assert.Equal(3, c.History.Count);
    }

    [Fact]
    public void Automatic_triage_cannot_be_applied_twice()
    {
        var c = NewCase();
        c.ApplyAutomaticTriage(Decision(0.9), 0.8, Clock);

        Assert.Throws<DomainException>(() => c.ApplyAutomaticTriage(Decision(0.9), 0.8, Clock));
    }

    [Fact]
    public void Snapshot_roundtrip_preserves_state()
    {
        var c = NewCase();
        c.ApplyAutomaticTriage(Decision(0.9), 0.8, Clock);

        var restored = Case.Rehydrate(c.ToSnapshot());

        AssertSameState(c, restored);
        Assert.Empty(restored.DomainEvents);
    }

    [Fact]
    public void Snapshot_survives_json_serialization_used_by_dapr()
    {
        var c = NewCase();
        c.ApplyAutomaticTriage(Decision(0.6, "date of arrival"), 0.8, Clock);

        var json = System.Text.Json.JsonSerializer.Serialize(c.ToSnapshot(), System.Text.Json.JsonSerializerOptions.Web);
        var restored = Case.Rehydrate(System.Text.Json.JsonSerializer.Deserialize<CaseSnapshot>(json, System.Text.Json.JsonSerializerOptions.Web)!);

        AssertSameState(c, restored);
        Assert.Equal(["date of arrival"], restored.Triage!.MissingInformation);
    }

    private static void AssertSameState(Case expected, Case actual)
    {
        Assert.Equal(expected.Id, actual.Id);
        Assert.Equal(expected.Reference, actual.Reference);
        Assert.Equal(expected.Status, actual.Status);
        Assert.Equal(expected.Triage!.ProcedureCode, actual.Triage!.ProcedureCode);
        Assert.Equal(expected.Triage.Confidence, actual.Triage.Confidence);
        Assert.Equal(expected.History, actual.History);
    }
}
