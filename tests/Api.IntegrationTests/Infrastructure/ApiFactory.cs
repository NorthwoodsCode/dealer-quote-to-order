using DealerQuoteToOrder.Api;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

/// <summary>
/// Hosts the storefront Api in-process against a private SQLite file with a known admin token.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<ApiAssembly>
{
    /// <summary>The admin bearer token the hosted Api accepts.</summary>
    public const string AdminToken = "test-admin-token-0123456789abcdef0123456789abcdef";

    private readonly string databasePath = Path.Combine(Path.GetTempPath(), $"dqo-api-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("DATABASE_PATH", databasePath);
        builder.UseSetting("DEMO_ADMIN_TOKEN", AdminToken);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing)
        {
            return;
        }

        SqliteConnection.ClearAllPools();
        foreach (string suffix in new[] { string.Empty, "-wal", "-shm" })
        {
            File.Delete(databasePath + suffix);
        }
    }
}
