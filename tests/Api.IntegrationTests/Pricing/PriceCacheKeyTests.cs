using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Api.Erp;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using DealerQuoteToOrder.Api.Pricing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Pricing;

public sealed class PriceCacheKeyTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<(string Default, string Other)> ShipTosAsync(AppDbContext db, string customerId)
    {
        List<ShipToEntity> shipTos = await db.ShipTos.AsNoTracking().Where(shipTo => shipTo.CustomerId == customerId).OrderBy(shipTo => shipTo.Id).ToListAsync(Ct);
        return (shipTos.Single(shipTo => shipTo.IsDefault).Id, shipTos.First(shipTo => !shipTo.IsDefault).Id);
    }

    [Fact]
    public async Task Each_ship_to_gets_its_own_cache_row_with_the_warehouse_and_currency_in_the_key()
    {
        factory.ErpDown = false;
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        PriceService prices = scope.ServiceProvider.GetRequiredService<PriceService>();
        (string defaultShipTo, string otherShipTo) = await ShipTosAsync(db, "HOMETOWN");

        PriceOutcome? first = await prices.TryGetAsync("HOMETOWN", defaultShipTo, "ENTRY-DOOR-SYS", "EA", 31, Ct);
        PriceOutcome? second = await prices.TryGetAsync("HOMETOWN", otherShipTo, "ENTRY-DOOR-SYS", "EA", 31, Ct);

        first.ShouldNotBeNull().Source.ShouldBe("live");
        second.ShouldNotBeNull().Source.ShouldBe("live");
        List<PriceCacheEntity> rows = await db.PriceCache.AsNoTracking().Where(row => row.CustomerId == "HOMETOWN" && row.ProductId == "ENTRY-DOOR-SYS" && row.Qty == 31).ToListAsync(Ct);
        rows.Select(row => row.ShipToId).Order().ShouldBe(new[] { defaultShipTo, otherShipTo }.Order());
        rows.ShouldAllBe(row => row.WarehouseId == ErpDefaults.Warehouse && row.Currency == ErpDefaults.Currency);
    }

    [Fact]
    public async Task A_stale_answer_is_only_served_for_the_ship_to_it_was_stored_for()
    {
        factory.ErpDown = false;
        string defaultShipTo;
        string otherShipTo;
        await using (AsyncServiceScope warm = factory.Services.CreateAsyncScope())
        {
            (defaultShipTo, otherShipTo) = await ShipTosAsync(warm.ServiceProvider.GetRequiredService<AppDbContext>(), "HOMETOWN");
            await warm.ServiceProvider.GetRequiredService<PriceService>().TryGetAsync("HOMETOWN", defaultShipTo, "ENTRY-DOOR-SYS", "EA", 32, Ct);
        }

        factory.ErpDown = true;
        try
        {
            await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
            PriceService prices = scope.ServiceProvider.GetRequiredService<PriceService>();

            PriceOutcome? same = await prices.TryGetAsync("HOMETOWN", defaultShipTo, "ENTRY-DOOR-SYS", "EA", 32, Ct);
            PriceOutcome? other = await prices.TryGetAsync("HOMETOWN", otherShipTo, "ENTRY-DOOR-SYS", "EA", 32, Ct);

            same.ShouldNotBeNull().Source.ShouldBe("stale");
            other.ShouldBeNull();
        }
        finally
        {
            factory.ErpDown = false;
        }
    }

    [Fact]
    public async Task Without_a_ship_to_the_customers_default_ship_to_is_used()
    {
        factory.ErpDown = false;
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (string defaultShipTo, _) = await ShipTosAsync(db, "HOMETOWN");

        await scope.ServiceProvider.GetRequiredService<PriceService>().TryGetAsync("HOMETOWN", null, "ENTRY-DOOR-SYS", "EA", 33, Ct);

        PriceCacheEntity row = await db.PriceCache.AsNoTracking().SingleAsync(candidate => candidate.CustomerId == "HOMETOWN" && candidate.ProductId == "ENTRY-DOOR-SYS" && candidate.Qty == 33, Ct);
        row.ShipToId.ShouldBe(defaultShipTo);
    }
}
