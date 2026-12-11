using DealerQuoteToOrder.MockErp;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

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

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("MOCKERP_CLIENT_ID", ClientId);
        builder.UseSetting("MOCKERP_CLIENT_SECRET", ClientSecret);
        builder.UseSetting("MOCKERP_SERVICE_USER", ServiceUser);
        builder.UseSetting("MOCKERP_SERVICE_PASSWORD", ServicePassword);
    }
}
