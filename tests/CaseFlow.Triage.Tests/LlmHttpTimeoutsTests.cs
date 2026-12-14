using CaseFlow.Triage.Api;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;

namespace CaseFlow.Triage.Tests;

public sealed class LlmHttpTimeoutsTests
{
    [Fact]
    public void Slow_model_calls_are_not_cut_by_the_default_timeouts()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.AddServiceDefaults();
        builder.Services.AddLlmHttpTimeouts();
        using var host = builder.Build();

        var options = host.Services.GetRequiredService<IOptionsMonitor<HttpStandardResilienceOptions>>().Get("any-standard");
        using var client = host.Services.GetRequiredService<IHttpClientFactory>().CreateClient("any");

        Assert.Equal(LlmHttpTimeouts.Attempt, options.AttemptTimeout.Timeout);
        Assert.Equal(LlmHttpTimeouts.Total, options.TotalRequestTimeout.Timeout);
        Assert.Equal(Timeout.InfiniteTimeSpan, client.Timeout);
    }
}
