using CaseFlow.Triage.Api.Agents;

namespace CaseFlow.Triage.Tests;

public sealed class RequirementVerificationTests
{
    private const string Text = "Me han cobrado dos veces el recibo del IBI,\n340 euros cada vez.";

    [Theory]
    [InlineData("340 euros", false)]
    [InlineData("\"recibo del ibi, 340  EUROS\".", false)] // quotes, casing and line breaks do not matter
    [InlineData("500 euros", true)] // invented quote
    [InlineData("", true)]
    public void Requirement_is_provided_only_with_a_real_quote(string evidence, bool missing)
    {
        var result = RequirementVerification.FindMissing(["amount"], [new("Amount", evidence)], Text);

        Assert.Equal(missing, result.Length == 1);
    }

    [Fact]
    public void Requirement_the_model_skipped_is_missing() =>
        Assert.Equal(["amount"], RequirementVerification.FindMissing(["amount"], null, Text));
}
