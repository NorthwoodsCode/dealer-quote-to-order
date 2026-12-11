using System.Net;
using System.Net.Http.Json;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Pricing;

public sealed class InventoryTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Uri Inventory = new("/api/v1/realtimeinventory", UriKind.Relative);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<HttpClient> AnonymousAsync()
    {
        factory.ErpDown = false;
        HttpClient client = factory.CreateClient();
        await client.PrimeAntiForgeryAsync();
        return client;
    }

    [Fact]
    public async Task Anonymous_callers_see_availability_per_warehouse_with_names()
    {
        using HttpClient client = await AnonymousAsync();

        using HttpResponseMessage response = await client.PostAsJsonAsync(Inventory, new { productIds = new[] { "LAP-8-PINE", "DR-FG-32-80-HL" } }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        InventoryResponseDocument body = await response.ReadAsync<InventoryResponseDocument>();
        InventoryResultDocument stocked = body.Results[0];
        stocked.ProductId.ShouldBe("LAP-8-PINE");
        stocked.Source.ShouldBe("live");
        stocked.Warehouses.Select(warehouse => (warehouse.WarehouseId, warehouse.Available)).ShouldBe([("WI1", 173), ("MN1", 46), ("PA1", 99)]);
        stocked.Warehouses.ShouldAllBe(warehouse => warehouse.Name.Length > 0 && warehouse.Uom == "EA");
        body.Results[1].Warehouses.ShouldAllBe(warehouse => warehouse.Available == 0);
    }

    [Fact]
    public async Task A_made_to_order_product_has_an_empty_warehouse_list()
    {
        using HttpClient client = await AnonymousAsync();

        using HttpResponseMessage response = await client.PostAsJsonAsync(Inventory, new { productIds = new[] { "ENTRY-DOOR-SYS" } }, Ct);

        InventoryResponseDocument body = await response.ReadAsync<InventoryResponseDocument>();
        body.Results.ShouldHaveSingleItem().Warehouses.ShouldBeEmpty();
    }

    [Fact]
    public async Task Empty_oversized_and_unknown_requests_are_validation_problems()
    {
        using HttpClient client = await AnonymousAsync();

        using HttpResponseMessage empty = await client.PostAsJsonAsync(Inventory, new { productIds = Array.Empty<string>() }, Ct);
        using HttpResponseMessage oversized = await client.PostAsJsonAsync(Inventory, new { productIds = Enumerable.Repeat("LAP-8-PINE", 51).ToArray() }, Ct);
        using HttpResponseMessage unknown = await client.PostAsJsonAsync(Inventory, new { productIds = new[] { "LAP-8-PINE", "NOPE" } }, Ct);

        empty.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        oversized.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        unknown.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await unknown.ReadProblemAsync()).Errors.ShouldNotBeNull().ShouldContainKey("productIds[1]");
    }

    [Fact]
    public async Task A_cached_answer_is_stale_when_the_ERP_is_down_and_503_without_one()
    {
        using HttpClient client = await AnonymousAsync();
        using HttpResponseMessage warm = await client.PostAsJsonAsync(Inventory, new { productIds = new[] { "TRIMBD-1X4-PN" } }, Ct);
        InventoryResultDocument live = (await warm.ReadAsync<InventoryResponseDocument>()).Results.ShouldHaveSingleItem();
        factory.ErpDown = true;
        try
        {
            using HttpResponseMessage stale = await client.PostAsJsonAsync(Inventory, new { productIds = new[] { "TRIMBD-1X4-PN" } }, Ct);
            using HttpResponseMessage cold = await client.PostAsJsonAsync(Inventory, new { productIds = new[] { "LAP-8-SLATE" } }, Ct);

            InventoryResultDocument served = (await stale.ReadAsync<InventoryResponseDocument>()).Results.ShouldHaveSingleItem();
            served.Source.ShouldBe("stale");
            served.AsOf.ShouldBe(live.AsOf);
            served.Warehouses.Select(warehouse => warehouse.Available).ShouldBe(live.Warehouses.Select(warehouse => warehouse.Available));
            cold.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            await cold.ReadProblemAsync();
        }
        finally
        {
            factory.ErpDown = false;
        }
    }
}
