using CaseFlow.Contracts;

namespace CaseFlow.IntegrationTests;

/// <summary>
/// The outbox is configured in the state store component, and the other tests run on a test copy of it.
/// Without this, the real component could lose the settings and no case would ever be triaged (ADR 0009).
/// </summary>
public sealed class OutboxConfigurationTests
{
    [Theory]
    [InlineData("statestore.yaml", Topics.CaseSubmitted)]
    [InlineData("statestore-status.yaml", Topics.CaseStatusChanged)]
    public void The_state_stores_of_a_local_run_publish_through_the_outbox(string component, string topic)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "CaseFlow.slnx")))
            root = root.Parent;
        Assert.NotNull(root);

        var lines = File.ReadAllLines(Path.Combine(root.FullName, "dapr", "components", component))
            .Select(line => line.Trim())
            .ToList();

        Assert.Equal(Topics.PubSubName, ValueOf(lines, "outboxPublishPubsub"));
        Assert.Equal(topic, ValueOf(lines, "outboxPublishTopic"));
    }

    private static string? ValueOf(List<string> lines, string name)
    {
        var at = lines.IndexOf($"- name: {name}");
        return at < 0 ? null : lines[at + 1]["value:".Length..].Trim();
    }
}
