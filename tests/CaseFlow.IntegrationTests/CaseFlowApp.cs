using System.Net;
using System.Net.Sockets;
using Aspire.Hosting;
using Aspire.Hosting.Testing;
using CaseFlow.AppHost;
using CaseFlow.IntegrationTests;
using Microsoft.Extensions.DependencyInjection;

[assembly: AssemblyFixture(typeof(CaseFlowApp))]

namespace CaseFlow.IntegrationTests;

/// <summary>
/// Starts the AppHost once for all tests. Needs `dapr init` (Redis on localhost:6379). Without it the
/// tests are skipped, unless CASEFLOW_REQUIRE_INTEGRATION is set, as it is in CI.
/// </summary>
public sealed class CaseFlowApp : IAsyncLifetime
{
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromMinutes(3);

    private FakeOllamaServer? _ollama;
    private FakeIdentityProvider? _identity;
    private DistributedApplication? _app;
    private string? _unavailable;

    public async ValueTask InitializeAsync()
    {
        if (!await IsRedisUpAsync())
        {
            _unavailable = "Redis is not reachable on localhost:6379. Run `dapr init` first.";
            if (Environment.GetEnvironmentVariable("CASEFLOW_REQUIRE_INTEGRATION") is not null)
                throw new InvalidOperationException(_unavailable);
            return;
        }

        using var timeout = new CancellationTokenSource(StartupTimeout);
        _ollama = await FakeOllamaServer.StartAsync();
        _identity = await FakeIdentityProvider.StartAsync();
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<AppHostMarker>(
            [
                $"--ConnectionStrings:chat-model=Endpoint={_ollama.Url};Model=fake",
                $"--Auth:Authority={_identity.Url}",
                $"--Dapr:ResourcesPath={Path.Combine(AppContext.BaseDirectory, "dapr")}",
                "--Web:Enabled=false",
                // Ports of its own, so the tests can run next to a local run.
                $"--Audit:Port={FreePorts(1)}",
                $"--Audit:StoragePort={FreePorts(3)}"
            ],
            timeout.Token);
        _app = await builder.BuildAsync(timeout.Token);
        await _app.StartAsync(timeout.Token);

        foreach (var service in new[] { "cases-api", "triage-api", "audit-functions" })
            await _app.ResourceNotifications.WaitForResourceHealthyAsync(service, timeout.Token);
    }

    /// <summary>A client of the Cases API with no token.</summary>
    public HttpClient CreateAnonymousClient(string service = "cases-api")
    {
        Assert.SkipWhen(_unavailable is not null, _unavailable ?? string.Empty);
        return _app!.CreateHttpClient(service);
    }

    public HttpClient CreateCitizenClient(string user = "citizen") => CreateSignedInClient(user, "citizen");

    public HttpClient CreateOfficerClient() => CreateSignedInClient("officer", "civil-servant");

    private HttpClient CreateSignedInClient(string user, string role)
    {
        var client = CreateAnonymousClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", _identity!.Token(user, role));
        return client;
    }

    /// <summary>The first of <paramref name="count"/> consecutive ports that are free now.</summary>
    private static int FreePorts(int count)
    {
        while (true)
        {
            var listeners = new List<TcpListener>();
            try
            {
                var first = 0;
                for (var i = 0; i < count; i++)
                {
                    var listener = new TcpListener(IPAddress.Loopback, i == 0 ? 0 : first + i);
                    listener.Start();
                    listeners.Add(listener);
                    if (i == 0) first = ((IPEndPoint)listener.LocalEndpoint).Port;
                }

                return first;
            }
            catch (SocketException)
            {
                // One of the following ports is taken: try another block.
            }
            finally
            {
                listeners.ForEach(l => l.Dispose());
            }
        }
    }

    public HttpClient CreateAuditClient(string? role = null)
    {
        var client = CreateAnonymousClient("audit-functions");
        if (role is not null)
            client.DefaultRequestHeaders.Authorization = new("Bearer", _identity!.Token("officer", role));
        return client;
    }

    private static async Task<bool> IsRedisUpAsync()
    {
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync("localhost", 6379).WaitAsync(TimeSpan.FromSeconds(2));
            return true;
        }
        catch (Exception e) when (e is SocketException or TimeoutException)
        {
            return false;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is not null) await _app.DisposeAsync();
        if (_ollama is not null) await _ollama.DisposeAsync();
        if (_identity is not null) await _identity.DisposeAsync();
    }
}
