using System.Net;
using System.Net.Http.Json;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Pricing;

public sealed class PricingTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Uri Pricing = new("/api/v1/realtimepricing", UriKind.Relative);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static object Line(string productId, string uom = "EA", int qty = 1) => new { productId, uom, qty };

    private async Task<HttpClient> BuyerAsync(string email = "buyer@hometown.demo")
    {
        factory.ErpDown = false;
        HttpClient client = factory.CreateClient();
        using HttpResponseMessage signIn = await client.SignInAsync(email);
        signIn.StatusCode.ShouldBe(HttpStatusCode.Created);
        return client;
    }

    private static async Task<PricingResponseDocument> PriceOkAsync(HttpClient client, params object[] lines)
    {
        using HttpResponseMessage response = await client.PostAsJsonAsync(Pricing, new { lines }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.ReadAsync<PricingResponseDocument>();
    }

    [Fact]
    public async Task Signed_out_pricing_is_unauthorized()
    {
        using HttpClient client = factory.CreateClient();
        await client.PrimeAntiForgeryAsync();

        using HttpResponseMessage response = await client.PostAsJsonAsync(Pricing, new { lines = new[] { Line("ENTRY-DOOR-SYS") } }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await response.ReadProblemAsync();
    }

    [Fact]
    public async Task The_ops_user_has_no_customer_and_is_forbidden()
    {
        using HttpClient client = await BuyerAsync("ops@northwoods.demo");

        using HttpResponseMessage response = await client.PostAsJsonAsync(Pricing, new { lines = new[] { Line("ENTRY-DOOR-SYS") } }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await response.ReadProblemAsync();
    }

    [Fact]
    public async Task Customers_get_their_own_contract_prices_for_the_same_item()
    {
        using HttpClient hometown = await BuyerAsync("buyer@hometown.demo");
        using HttpClient lakeside = await BuyerAsync("buyer@lakeside.demo");

        PriceResultDocument forHometown = (await PriceOkAsync(hometown, Line("ENTRY-DOOR-SYS"))).Results.ShouldHaveSingleItem();
        PriceResultDocument forLakeside = (await PriceOkAsync(lakeside, Line("ENTRY-DOOR-SYS"))).Results.ShouldHaveSingleItem();

        forHometown.UnitPrice.ShouldBe(634.00m);
        forLakeside.UnitPrice.ShouldBe(606.00m);
        forHometown.ListPrice.ShouldBe(689.00m);
        forHometown.Source.ShouldBe("live");
        forHometown.Currency.ShouldBe("USD");
    }

    [Fact]
    public async Task A_line_carries_unit_scaling_extension_and_breaks_in_request_order()
    {
        using HttpClient client = await BuyerAsync("buyer@lakeside.demo");

        PricingResponseDocument response = await PriceOkAsync(client, Line("LAP-8-PINE", "PK", 3), Line("ENTRY-DOOR-SYS", "EA", 2));

        response.Results.Select(result => result.ProductId).ShouldBe(["LAP-8-PINE", "ENTRY-DOOR-SYS"]);
        PriceResultDocument pack = response.Results[0];
        pack.UnitPrice.ShouldBe(31.74m);
        pack.ExtendedPrice.ShouldBe(95.22m);
        pack.Breaks.ShouldNotBeNull().Select(priceBreak => priceBreak.MinQty).ShouldBe([3, 12, 48]);
        response.Results[1].ExtendedPrice.ShouldBe(1212.00m);
    }

    [Fact]
    public async Task An_empty_or_oversized_list_is_a_validation_problem()
    {
        using HttpClient client = await BuyerAsync();

        using HttpResponseMessage empty = await client.PostAsJsonAsync(Pricing, new { lines = Array.Empty<object>() }, Ct);
        using HttpResponseMessage oversized = await client.PostAsJsonAsync(Pricing, new { lines = Enumerable.Repeat(Line("ENTRY-DOOR-SYS"), 51).ToArray() }, Ct);
        using HttpResponseMessage missing = await client.PostAsJsonAsync(Pricing, new { }, Ct);

        foreach (HttpResponseMessage response in new[] { empty, oversized, missing })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await response.ReadProblemAsync()).Errors.ShouldNotBeNull().ShouldContainKey("lines");
        }
    }

    [Fact]
    public async Task Fifty_lines_are_accepted()
    {
        using HttpClient client = await BuyerAsync();

        PricingResponseDocument response = await PriceOkAsync(client, Enumerable.Repeat(Line("ENTRY-DOOR-SYS"), 50).ToArray());

        response.Results.Count.ShouldBe(50);
    }

    [Fact]
    public async Task Bad_lines_are_reported_with_their_index_and_field()
    {
        using HttpClient client = await BuyerAsync();

        using HttpResponseMessage response = await client.PostAsJsonAsync(
            Pricing,
            new { lines = new object[] { Line("ENTRY-DOOR-SYS"), Line("NOPE"), Line("ENTRY-DOOR-SYS", "CT"), Line("LAP-8-PINE", "EA", 0), Line("LAP-8-PINE", "EA", 10000) } },
            Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        Dictionary<string, string[]> errors = (await response.ReadProblemAsync()).Errors.ShouldNotBeNull();
        errors.Keys.Order().ShouldBe(["lines[1].productId", "lines[2].uom", "lines[3].qty", "lines[4].qty"]);
    }

    [Fact]
    public async Task A_cached_price_is_served_as_stale_with_its_original_time_when_the_ERP_is_down()
    {
        using HttpClient client = await BuyerAsync();
        PriceResultDocument live = (await PriceOkAsync(client, Line("ENTRY-DOOR-SYS", "EA", 7))).Results.ShouldHaveSingleItem();
        factory.ErpDown = true;
        try
        {
            PriceResultDocument stale = (await PriceOkAsync(client, Line("ENTRY-DOOR-SYS", "EA", 7))).Results.ShouldHaveSingleItem();

            live.Source.ShouldBe("live");
            stale.Source.ShouldBe("stale");
            stale.AsOf.ShouldBe(live.AsOf);
            stale.UnitPrice.ShouldBe(live.UnitPrice);
        }
        finally
        {
            factory.ErpDown = false;
        }
    }

    [Fact]
    public async Task With_no_cached_price_and_the_ERP_down_the_whole_request_is_503()
    {
        using HttpClient client = await BuyerAsync();
        await PriceOkAsync(client, Line("ENTRY-DOOR-SYS", "EA", 8));
        factory.ErpDown = true;
        try
        {
            using HttpResponseMessage response = await client.PostAsJsonAsync(Pricing, new { lines = new[] { Line("ENTRY-DOOR-SYS", "EA", 8), Line("ENTRY-DOOR-SYS", "EA", 9) } }, Ct);

            response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            await response.ReadProblemAsync();
        }
        finally
        {
            factory.ErpDown = false;
        }
    }

    [Fact]
    public async Task Another_customers_cache_is_never_served()
    {
        using HttpClient hometown = await BuyerAsync("buyer@hometown.demo");
        await PriceOkAsync(hometown, Line("ENTRY-DOOR-SYS", "EA", 11));
        using HttpClient lakeside = await BuyerAsync("buyer@lakeside.demo");
        factory.ErpDown = true;
        try
        {
            using HttpResponseMessage response = await lakeside.PostAsJsonAsync(Pricing, new { lines = new[] { Line("ENTRY-DOOR-SYS", "EA", 11) } }, Ct);

            response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        }
        finally
        {
            factory.ErpDown = false;
        }
    }
}
