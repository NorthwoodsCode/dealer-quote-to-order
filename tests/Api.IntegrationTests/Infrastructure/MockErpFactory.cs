using DealerQuoteToOrder.MockErp;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

/// <summary>
/// Hosts the ERP mock in-process with known client and service credentials.
/// </summary>
public sealed class MockErpFactory : WebApplicationFactory<MockErpAssembly>
{
    /// <summary>OAuth client id the mock accepts.</summary>
    public const string ClientId = "test-client";

    /// <summary>OAuth client secret the mock accepts.</summary>
    public const string ClientSecret = "test-client-secret-0123456789abcdef";

    /// <summary>Service user name for the password grant.</summary>
    public const string ServiceUser = "svc-test";

    /// <summary>Service user password for the password grant.</summary>
    public const string ServicePassword = "test-service-password-0123456789abcdef";

    /// <summary>Shared secret the mock signs its ship events with, and the Api hosted beside it expects.</summary>
    public const string EventsSecret = "test-events-secret-0123456789abcdef";

    /// <summary>The address the mock posts events to; the handler below stands in for the network.</summary>
    public const string ApiUrl = "http://api.test";

    /// <summary>Builds the handler the mock's event client sends through; a refused connection when unset, as if no Api listened.</summary>
    public Func<HttpMessageHandler>? ApiHandler { get; set; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("MOCKERP_CLIENT_ID", ClientId);
        builder.UseSetting("MOCKERP_CLIENT_SECRET", ClientSecret);
        builder.UseSetting("MOCKERP_SERVICE_USER", ServiceUser);
        builder.UseSetting("MOCKERP_SERVICE_PASSWORD", ServicePassword);
        builder.UseSetting("API_URL", ApiUrl);
        builder.UseSetting("ERP_EVENTS_SECRET", EventsSecret);
        builder.ConfigureTestServices(services => services
            .AddHttpClient("api-events")
            .ConfigurePrimaryHttpMessageHandler(() => ApiHandler?.Invoke() ?? new RefusedHandler()));
    }

    private sealed class RefusedHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("No Api listens for this mock's events.");
    }
}
