using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using DealerQuoteToOrder.Api.IntegrationTests.MockErp;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DealerQuoteToOrder.Api.IntegrationTests.Pricing;

/// <summary>Gate G1: a very slow ERP does not slow the storefront down; it answers from the cache and says so.</summary>
public sealed class ResiliencePipelineTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Uri Pricing = new("/api/v1/realtimepricing", UriKind.Relative);
    private static readonly Uri Inventory = new("/api/v1/realtimeinventory", UriKind.Relative);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<HttpClient> SlowErpAsync(HttpClient mock)
    {
        await mock.SetChaosAsync(new { latencyMs = 3000 });
        factory.CloseErpBreaker();
        return mock;
    }

    private async Task ErpRecoversAsync(HttpClient mock)
    {
        await mock.SetChaosAsync(new { latencyMs = 0 });
        factory.CloseErpBreaker();
    }

    [Fact]
    public async Task G1_With_a_3000_ms_ERP_latency_pricing_answers_from_the_cache_as_stale_in_under_1200_ms()
    {
        using HttpClient buyer = await factory.SignedInAsync("buyer@hometown.demo");
        var body = new { lines = new[] { new { productId = "ENTRY-DOOR-SYS", uom = "EA", qty = 21 } } };
        using HttpResponseMessage warm = await buyer.PostAsJsonAsync(Pricing, body, Ct);
        PriceResultDocument live = (await warm.ReadAsync<PricingResponseDocument>()).Results.ShouldHaveSingleItem();
        using HttpClient mock = await factory.CreateErpClientAsync();
        await SlowErpAsync(mock);
        try
        {
            Stopwatch clock = Stopwatch.StartNew();
            using HttpResponseMessage response = await buyer.PostAsJsonAsync(Pricing, body, Ct);
            clock.Stop();

            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            PriceResultDocument stale = (await response.ReadAsync<PricingResponseDocument>()).Results.ShouldHaveSingleItem();
            clock.ElapsedMilliseconds.ShouldBeLessThan(1200);
            live.Source.ShouldBe("live");
            stale.Source.ShouldBe("stale");
            stale.AsOf.ShouldBe(live.AsOf);
            stale.UnitPrice.ShouldBe(live.UnitPrice);
        }
        finally
        {
            await ErpRecoversAsync(mock);
        }
    }

    [Fact]
    public async Task G1_With_a_3000_ms_ERP_latency_availability_answers_from_the_cache_as_stale_in_under_1200_ms()
    {
        using HttpClient client = await factory.SignedInAsync("buyer@hometown.demo");
        var body = new { productIds = new[] { "LAP-8-PINE", "LAP-8-SLATE" } };
        using HttpResponseMessage warm = await client.PostAsJsonAsync(Inventory, body, Ct);
        InventoryResponseDocument live = await warm.ReadAsync<InventoryResponseDocument>();
        using HttpClient mock = await factory.CreateErpClientAsync();
        await SlowErpAsync(mock);
        try
        {
            Stopwatch clock = Stopwatch.StartNew();
            using HttpResponseMessage response = await client.PostAsJsonAsync(Inventory, body, Ct);
            clock.Stop();

            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            InventoryResponseDocument stale = await response.ReadAsync<InventoryResponseDocument>();
            clock.ElapsedMilliseconds.ShouldBeLessThan(1200);
            live.Results.Select(result => result.Source).ShouldAllBe(source => source == "live");
            stale.Results.Select(result => result.Source).ShouldAllBe(source => source == "stale");
            stale.Results.Select(result => result.AsOf).ShouldBe(live.Results.Select(result => result.AsOf));
        }
        finally
        {
            await ErpRecoversAsync(mock);
        }
    }

    [Fact]
    public async Task With_a_cache_TTL_a_second_price_and_a_second_availability_answer_come_from_the_cache_without_an_ERP_request()
    {
        using WebApplicationFactory<ApiAssembly> cached = factory.WithSettings(("Pricing:CacheTtlSeconds", "60"));
        using HttpClient client = cached.CreateClient();
        using HttpResponseMessage signIn = await client.SignInAsync("buyer@lakeside.demo");
        signIn.StatusCode.ShouldBe(HttpStatusCode.Created);
        var prices = new { lines = new[] { new { productId = "ENTRY-DOOR-SYS", uom = "EA", qty = 22 } } };
        var stock = new { productIds = new[] { "CAULK-WHITE" } };
        using HttpResponseMessage firstPrice = await client.PostAsJsonAsync(Pricing, prices, Ct);
        using HttpResponseMessage firstStock = await client.PostAsJsonAsync(Inventory, stock, Ct);
        firstPrice.StatusCode.ShouldBe(HttpStatusCode.OK);
        firstStock.StatusCode.ShouldBe(HttpStatusCode.OK);
        factory.ErpRequests.Clear();

        using HttpResponseMessage secondPrice = await client.PostAsJsonAsync(Pricing, prices, Ct);
        using HttpResponseMessage secondStock = await client.PostAsJsonAsync(Inventory, stock, Ct);

        PriceResultDocument livePrice = (await firstPrice.ReadAsync<PricingResponseDocument>()).Results.ShouldHaveSingleItem();
        PriceResultDocument cachedPrice = (await secondPrice.ReadAsync<PricingResponseDocument>()).Results.ShouldHaveSingleItem();
        livePrice.Source.ShouldBe("live");
        cachedPrice.Source.ShouldBe("cache");
        cachedPrice.AsOf.ShouldBe(livePrice.AsOf);
        cachedPrice.UnitPrice.ShouldBe(livePrice.UnitPrice);
        cachedPrice.Breaks.ShouldBe(livePrice.Breaks);
        (await firstStock.ReadAsync<InventoryResponseDocument>()).Results.Single().Source.ShouldBe("live");
        (await secondStock.ReadAsync<InventoryResponseDocument>()).Results.Single().Source.ShouldBe("cache");
        factory.ErpRequests.ShouldBeEmpty();
    }
}
