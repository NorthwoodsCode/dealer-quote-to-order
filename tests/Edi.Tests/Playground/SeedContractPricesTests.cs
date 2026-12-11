using DealerQuoteToOrder.Domain.Preview;
using DealerQuoteToOrder.Domain.Seed;
using DealerQuoteToOrder.Edi.Mapping;

namespace DealerQuoteToOrder.Edi.Tests.Playground;

public sealed class SeedContractPricesTests
{
    private static readonly SeedContractPrices Prices = new(SeedData.Load(), "BIGBOX");

    [Fact]
    public void A_sold_unit_is_priced_per_unit_with_the_quantity_break_applied()
    {
        Prices.Quote("TRIMBD-1X4-PN", "EA", 24)!.UnitPrice.ShouldBe(8.29m);
        Prices.Quote("TRIMBD-1X4-PN", "EA", 50)!.UnitPrice.ShouldBe(7.79m);
        Prices.Quote("CAULK-WHITE", "CT", 10)!.UnitPrice.ShouldBe(56.04m);
    }

    [Fact]
    public void The_quote_names_the_product_and_lists_every_unit_it_is_sold_in()
    {
        ContractQuote quote = Prices.Quote("LOCKSET-SATIN", "PK", 1)!;

        (quote.ProductId, quote.ProductName, quote.Uom).ShouldBe(("LOCKSET-SATIN", "Lockset Satin", "PK"));
        quote.Units.Select(unit => (unit.Uom, unit.Factor)).ShouldBe([("EA", 1), ("PK", 2)]);
    }

    [Fact]
    public void A_unit_the_product_does_not_sell_is_quoted_at_the_base_unit()
    {
        ContractQuote quote = Prices.Quote("DR-ST-36-80-6P", "CT", 1)!;

        (quote.Uom, quote.UnitPrice).ShouldBe(("EA", 408.00m));
    }

    [Fact]
    public void An_unknown_product_or_a_quantity_below_one_gives_no_quote()
    {
        Prices.Quote("NOT-A-PRODUCT", "EA", 1).ShouldBeNull();
        Prices.Quote("TRIMBD-1X4-PN", "EA", 0).ShouldBeNull();
    }

    [Fact]
    public void Prices_follow_the_customer_the_source_was_made_for()
    {
        SeedContractPrices lakeside = new(SeedData.Load(), "LAKESIDE");

        lakeside.Quote("TRIMBD-1X4-PN", "EA", 1)!.UnitPrice.ShouldBe(8.58m);
        new SeedContractPrices(SeedData.Load(), "NOBODY").Quote("TRIMBD-1X4-PN", "EA", 1).ShouldBeNull();
    }
}
