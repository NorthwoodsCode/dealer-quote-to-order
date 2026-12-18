using DealerQuoteToOrder.Api.IntegrationTests.MockErp;
using DealerQuoteToOrder.Api.Outbox;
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
    private readonly string ediRoot = Path.Combine(Path.GetTempPath(), $"dqo-edi-{Guid.NewGuid():N}");

    public ApiFactory()
    {
        EdiTestRoot.Create(ediRoot);
        mockErp.ApiHandler = () => Server.CreateHandler();
    }

    /// <summary>The temporary EDI folder this host uses: a copy of the repository's partners and fixtures, plus the LAKEPART, HOLDPART and CONTRACTPART partners.</summary>
    public string EdiRoot => ediRoot;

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
        builder.UseSetting("EDI_ROOT", ediRoot);
        builder.UseSetting("Edi:PollIntervalMs", "50");
        builder.UseSetting("ERP_EVENTS_SECRET", MockErpFactory.EventsSecret);
        builder.ConfigureTestServices(services =>
        {
            services.ConfigureHttpClientDefaults(defaults => defaults.ConfigurePrimaryHttpMessageHandler(() =>
                new ErpSwitchHandler(this) { InnerHandler = mockErp.Server.CreateHandler() }));
            services.AddSingleton(this);
            services.AddHostedService<BreakerRegistrar>();
        });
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

    /// <summary>Closes the circuit breaker of the ERP read client in every host built from this factory.</summary>
    public void CloseErpBreaker()
    {
        foreach (CircuitBreakerManualControl control in breakers.Keys)
        {
            control.CloseAsync(CancellationToken.None).GetAwaiter().GetResult();
        }
    }

    /// <summary>Remembers a host's breaker control; called by <see cref="BreakerRegistrar"/>.</summary>
    public void RegisterBreaker(CircuitBreakerManualControl control) => breakers[control] = 0;

    /// <summary>Forgets a stopped host's breaker control; called by <see cref="BreakerRegistrar"/>.</summary>
    public void UnregisterBreaker(CircuitBreakerManualControl control) => breakers.TryRemove(control, out _);

    /// <summary>Number of upcoming ERP execute calls to answer with 401, to exercise the token refresh.</summary>
    public int RejectNextErpCalls { get; set; }

    /// <summary>Number of upcoming ERP execute calls to answer with a business-error envelope (UNKNOWN_ITEM).</summary>
    public int RejectNextErpCallsWithBusinessError { get; set; }

    private readonly System.Collections.Concurrent.ConcurrentDictionary<CircuitBreakerManualControl, byte> breakers = new();
    private int erpCalls;

    /// <summary>
    /// Once this many M3 calls have passed since <see cref="ResetErpCalls"/>, every further one fails with a transport error
    /// until it is cleared; it stands for a dispatcher that stopped after that many ERP calls.
    /// </summary>
    public int? FailAfterErpCalls { get; set; }

    /// <summary>
    /// The 1-based number, counted since <see cref="ResetErpCalls"/>, of the M3 call whose response is lost: the ERP processes it,
    /// then the Api sees a transport error, as when a connection drops after the work was done.
    /// </summary>
    public int? LoseResponseOfErpCall { get; set; }

    /// <summary>
    /// Cancelled when the next M3 call arrives, before the mock answers it, then cleared; it stands for a host that stops
    /// in the middle of a dispatch.
    /// </summary>
    public CancellationTokenSource? CancelOnNextErpCall { get; set; }

    /// <summary>Starts the M3 call count at zero.</summary>
    public void ResetErpCalls() => Interlocked.Exchange(ref erpCalls, 0);

    /// <summary>Takes the next M3 call number; used by the switch handler.</summary>
    public int NextErpCall() => Interlocked.Increment(ref erpCalls);

    /// <summary>
    /// Clears the call cut-off and the lost response, restarts the count and closes the read circuit breaker: the faults stand
    /// for a dispatcher that stopped, and the host that takes over starts with a closed breaker. Without the close, the cut-off
    /// calls of one test stay in the breaker's ten-second sampling window and can open it during the next test's dispatch,
    /// which made the resume tests depend on the order xunit ran them in.
    /// </summary>
    public void ClearErpFaults()
    {
        FailAfterErpCalls = null;
        LoseResponseOfErpCall = null;
        ResetErpCalls();
        CloseErpBreaker();
    }

    /// <summary>The background dispatcher's control; tests that call the dispatcher directly pause it first.</summary>
    public IOutboxControl Dispatcher => Services.GetRequiredService<IOutboxControl>();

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

        if (Directory.Exists(ediRoot))
        {
            Directory.Delete(ediRoot, recursive: true);
        }
    }
}
