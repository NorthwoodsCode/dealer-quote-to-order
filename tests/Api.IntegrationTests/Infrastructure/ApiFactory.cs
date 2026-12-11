using DealerQuoteToOrder.Api.IntegrationTests.MockErp;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Data.Sqlite;
using Polly.CircuitBreaker;

namespace DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

/// <summary>
/// Hosts the storefront Api in-process against a private SQLite file with a known admin token.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<ApiAssembly>
{
    /// <summary>The admin bearer token the hosted Api accepts.</summary>
    public const string AdminToken = "test-admin-token-0123456789abcdef0123456789abcdef";

    /// <summary>The ERP base URL the Api is configured with; requests are routed in-process to the mock.</summary>
    public const string ErpUrl = "http://mockerp.test";

    private readonly MockErpFactory mockErp = new();
    private readonly string databasePath = Path.Combine(Path.GetTempPath(), $"dqo-api-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("DATABASE_PATH", databasePath);
        builder.UseSetting("DEMO_ADMIN_TOKEN", AdminToken);
        builder.UseSetting("MOCKERP_URL", ErpUrl);
        builder.UseSetting("MOCKERP_CLIENT_ID", MockErpFactory.ClientId);
        builder.UseSetting("MOCKERP_CLIENT_SECRET", MockErpFactory.ClientSecret);
        builder.UseSetting("MOCKERP_SERVICE_USER", MockErpFactory.ServiceUser);
        builder.UseSetting("MOCKERP_SERVICE_PASSWORD", MockErpFactory.ServicePassword);
        builder.UseSetting("Pricing:CacheTtlSeconds", "0");
        builder.UseSetting("Outbox:PollIntervalMs", "50");
        builder.UseSetting("Outbox:MaxAttempts", "3");
        builder.UseSetting("Outbox:BaseDelayMs", "20");
        builder.UseSetting("Outbox:StaleLockSeconds", "2");
        builder.UseSetting("Demo:NaiveRetry", "false");
        builder.ConfigureTestServices(services =>
            services.ConfigureHttpClientDefaults(defaults => defaults.ConfigurePrimaryHttpMessageHandler(() =>
                new ErpSwitchHandler(this) { InnerHandler = mockErp.Server.CreateHandler() })));
    }

    private bool erpDown;

    /// <summary>
    /// When true every call from the Api to the ERP fails with a transport error, as if the ERP were down.
    /// Switching it off also closes the read circuit breaker, as a recovered ERP would after the break duration,
    /// so a test never inherits an open breaker from the one before it.
    /// </summary>
    public bool ErpDown
    {
        get => erpDown;
        set
        {
            erpDown = value;
            if (!value)
            {
                CloseErpBreaker();
            }
        }
    }

    /// <summary>
    /// A host over the same database, ERP mock and switches with some configuration values replaced.
    /// The caller disposes it; use it instead of this factory's own host, not next to it.
    /// </summary>
    public WebApplicationFactory<ApiAssembly> WithSettings(params (string Key, string Value)[] settings) =>
        WithWebHostBuilder(builder =>
        {
            foreach ((string key, string value) in settings)
            {
                builder.UseSetting(key, value);
            }
        });

    /// <summary>Closes the circuit breaker of the ERP read client.</summary>
    public void CloseErpBreaker() =>
        Services.GetRequiredService<CircuitBreakerManualControl>().CloseAsync(CancellationToken.None).GetAwaiter().GetResult();

    /// <summary>Number of upcoming ERP execute calls to answer with 401, to exercise the token refresh.</summary>
    public int RejectNextErpCalls { get; set; }

    /// <summary>Number of upcoming ERP execute calls to answer with a business-error envelope (UNKNOWN_ITEM).</summary>
    public int RejectNextErpCallsWithBusinessError { get; set; }

    /// <summary>Every request the Api sent to the ERP's M3 routes, in order, as the absolute path; filled by the switch handler.</summary>
    public System.Collections.Concurrent.ConcurrentQueue<string> ErpRequests { get; } = new();

    /// <summary>Consumes one pending business-error rejection, when any is left.</summary>
    public bool TakeBusinessRejection()
    {
        if (RejectNextErpCallsWithBusinessError <= 0)
        {
            return false;
        }

        RejectNextErpCallsWithBusinessError--;
        return true;
    }

    /// <summary>The in-process ERP mock the Api talks to, for inspection and direct calls.</summary>
    public MockErpFactory MockErp => mockErp;

    /// <summary>Consumes one pending 401 rejection, when any is left.</summary>
    public bool TakeRejection()
    {
        if (RejectNextErpCalls <= 0)
        {
            return false;
        }

        RejectNextErpCalls--;
        return true;
    }

    /// <summary>Creates a client for the ERP mock that already carries a bearer token.</summary>
    public Task<HttpClient> CreateErpClientAsync() => mockErp.CreateAuthorizedClientAsync();

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing)
        {
            return;
        }

        mockErp.Dispose();

        SqliteConnection.ClearAllPools();
        foreach (string suffix in new[] { string.Empty, "-wal", "-shm" })
        {
            File.Delete(databasePath + suffix);
        }
    }
}
