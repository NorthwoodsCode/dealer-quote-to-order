using System.Net;
using System.Net.Http.Json;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Pricing;

public sealed class CacheConcurrencyTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Uri Pricing = new("/api/v1/realtimepricing", UriKind.Relative);
    private static readonly Uri Inventory = new("/api/v1/realtimeinventory", UriKind.Relative);

    [Fact]
    public async Task Parallel_pricing_requests_for_one_new_line_all_succeed_and_share_one_cache_row()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using HttpClient client = await factory.SignedInAsync("buyer@hometown.demo");
        var body = new { lines = new[] { new { productId = "DR-ST-36-80-6P", uom = "EA", qty = 7 } } };

        HttpResponseMessage[] responses = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(_ => client.PostAsJsonAsync(Pricing, body, ct)));

        responses.Select(response => response.StatusCode).ShouldAllBe(status => status == HttpStatusCode.OK);
        using IServiceScope scope = factory.Services.CreateScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.PriceCache.CountAsync(row => row.CustomerId == "HOMETOWN" && row.ProductId == "DR-ST-36-80-6P" && row.Uom == "EA" && row.Qty == 7, ct)).ShouldBe(1);
    }

    [Fact]
    public async Task Parallel_inventory_requests_for_one_new_product_all_succeed_and_share_one_cache_row()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using HttpClient client = factory.CreateClient();
        await client.PrimeAntiForgeryAsync();
        var body = new { productIds = new[] { "SLAB-FG-34-96" } };

        HttpResponseMessage[] responses = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(_ => client.PostAsJsonAsync(Inventory, body, ct)));

        responses.Select(response => response.StatusCode).ShouldAllBe(status => status == HttpStatusCode.OK);
        using IServiceScope scope = factory.Services.CreateScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.InventoryCache.CountAsync(row => row.ProductId == "SLAB-FG-34-96", ct)).ShouldBe(1);
    }
}
