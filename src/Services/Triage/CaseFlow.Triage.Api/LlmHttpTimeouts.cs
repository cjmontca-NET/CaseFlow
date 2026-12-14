using Microsoft.Extensions.Http.Resilience;

namespace CaseFlow.Triage.Api;

/// <summary>
/// A local LLM on CPU can take minutes to answer, far beyond the standard resilience defaults
/// (10 s per attempt, 30 s in total) and the 100 s default of <see cref="HttpClient.Timeout"/>.
/// </summary>
public static class LlmHttpTimeouts
{
    public static readonly TimeSpan Attempt = TimeSpan.FromMinutes(3);

    /// <summary>Keep it below <c>processingTimeout</c> in the pub/sub component, or messages are redelivered mid-flight.</summary>
    public static readonly TimeSpan Total = TimeSpan.FromMinutes(5);

    public static IServiceCollection AddLlmHttpTimeouts(this IServiceCollection services)
    {
        // Polly owns the deadline, so HttpClient must not cut the request first.
        services.ConfigureHttpClientDefaults(http =>
            http.ConfigureHttpClient(client => client.Timeout = Timeout.InfiniteTimeSpan));

        services.ConfigureAll<HttpStandardResilienceOptions>(options =>
        {
            options.AttemptTimeout.Timeout = Attempt;
            options.TotalRequestTimeout.Timeout = Total;
            options.CircuitBreaker.SamplingDuration = Attempt * 2; // must be at least twice the attempt timeout
            options.Retry.MaxRetryAttempts = 1; // retrying a slow generation only piles up load
        });

        return services;
    }
}
