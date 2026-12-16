using CaseFlow.Contracts;

namespace CaseFlow.IntegrationTests;

/// <summary>
/// The outbox is configured in the state store component, and the other tests run on a test copy of it.
/// Without this, the real component could lose the settings and no case would ever be triaged (ADR 0009).
/// </summary>
public sealed class OutboxConfigurationTests
{
    [Fact]
    public void The_state_store_of_a_local_run_publishes_submitted_cases_through_the_outbox()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "CaseFlow.slnx")))
            root = root.Parent;
        Assert.NotNull(root);

        var lines = File.ReadAllLines(Path.Combine(root.FullName, "dapr", "components", "statestore.yaml"))
            .Select(line => line.Trim())
            .ToList();

        Assert.Equal(Topics.PubSubName, ValueOf(lines, "outboxPublishPubsub"));
        Assert.Equal(Topics.CaseSubmitted, ValueOf(lines, "outboxPublishTopic"));
    }

    private static string? ValueOf(List<string> lines, string name)
    {
        var at = lines.IndexOf($"- name: {name}");
        return at < 0 ? null : lines[at + 1]["value:".Length..].Trim();
    }
}
