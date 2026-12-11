using System.Diagnostics;
using System.Net;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Storefront;

public sealed class OpsResetTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Uri Reset = new("/api/v1/ops/reset", UriKind.Relative);

    private static readonly Dictionary<string, int> SeedCounts = new()
    {
        ["customers"] = 3,
        ["shipTos"] = 6,
        ["users"] = 3,
        ["warehouses"] = 3,
        ["settings"] = 1,
        ["products"] = 64,
        ["carts"] = 0,
        ["orders"] = 1,
        ["outbox"] = 0,
        ["agentAudit"] = 0,
        ["priceCache"] = 128,
        ["inventoryCache"] = 64,
    };

    [Fact]
    public async Task Reset_without_credentials_is_unauthorized()
    {
        using HttpClient client = factory.CreateClient();
        await client.PrimeAntiForgeryAsync();

        using HttpResponseMessage response = await client.PostAsync(Reset, content: null, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await response.ReadProblemAsync();
    }

    [Fact]
    public async Task Reset_as_a_buyer_is_forbidden()
    {
        using HttpClient client = factory.CreateClient();
        using HttpResponseMessage signIn = await client.SignInAsync("buyer@hometown.demo");
        signIn.StatusCode.ShouldBe(HttpStatusCode.Created);

        using HttpResponseMessage response = await client.PostAsync(Reset, content: null, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await response.ReadProblemAsync();
    }

    [Fact]
    public async Task Reset_as_ops_without_the_anti_forgery_header_is_rejected()
    {
        using HttpClient client = factory.CreateClient();
        using HttpResponseMessage signIn = await client.SignInAsync("ops@northwoods.demo");
        signIn.StatusCode.ShouldBe(HttpStatusCode.Created);
        client.DefaultRequestHeaders.Remove(HttpClientExtensions.XsrfHeader);

        using HttpResponseMessage response = await client.PostAsync(Reset, content: null, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadProblemAsync()).Title.ShouldBe("Anti-forgery check failed");
    }

    [Fact]
    public async Task Reset_as_the_ops_user_succeeds()
    {
        using HttpClient client = factory.CreateClient();
        using HttpResponseMessage signIn = await client.SignInAsync("ops@northwoods.demo");
        signIn.StatusCode.ShouldBe(HttpStatusCode.Created);

        using HttpResponseMessage response = await client.PostAsync(Reset, content: null, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        ResetResultDocument result = await response.ReadAsync<ResetResultDocument>();
        result.Counts.ShouldBe(SeedCounts);
    }

    [Fact]
    public async Task Reset_with_a_wrong_bearer_token_is_unauthorized()
    {
        using HttpClient client = factory.CreateClient();
        client.UseBearer("not-the-admin-token");

        using HttpResponseMessage response = await client.PostAsync(Reset, content: null, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await response.ReadProblemAsync();
    }

    [Fact]
    public async Task Reset_with_the_admin_token_restores_the_seed_in_under_five_seconds()
    {
        using HttpClient client = factory.CreateClient();
        client.UseBearer(ApiFactory.AdminToken);
        await DisturbTheDatabaseAsync();

        Stopwatch clock = Stopwatch.StartNew();
        using HttpResponseMessage response = await client.PostAsync(Reset, content: null, TestContext.Current.CancellationToken);
        clock.Stop();

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        ResetResultDocument result = await response.ReadAsync<ResetResultDocument>();
        result.Counts.ShouldBe(SeedCounts);
        result.DurationMs.ShouldBeInRange(0, 5000);
        clock.ElapsedMilliseconds.ShouldBeLessThan(5000);
        result.ResetAt.ShouldBeInRange(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(1));

        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Warehouses.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(3);
        (await db.Customers.SingleAsync(customer => customer.Id == "HOMETOWN", TestContext.Current.CancellationToken)).Name.ShouldBe("Hometown Lumber");
        (await db.ShipTos.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(6);
    }

    private async Task DisturbTheDatabaseAsync()
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Warehouses.Remove(await db.Warehouses.SingleAsync(warehouse => warehouse.Id == "PA1", TestContext.Current.CancellationToken));
        (await db.Customers.SingleAsync(customer => customer.Id == "HOMETOWN", TestContext.Current.CancellationToken)).Name = "Renamed by a test";
        db.ShipTos.Remove(await db.ShipTos.SingleAsync(shipTo => shipTo.Id == "BIGBOX-DC21", TestContext.Current.CancellationToken));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }
}
