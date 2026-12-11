using DealerQuoteToOrder.Domain.Catalog;
using DealerQuoteToOrder.Domain.Pricing;
using DealerQuoteToOrder.Domain.Seed;

namespace DealerQuoteToOrder.Domain.Tests.Pricing;

public sealed class PriceCalculatorTests
{
    private static readonly Product Siding = new(
        "LAP-8-PINE",
        "Lap Siding Panel 8in Pine",
        ProductCategory.Siding,
        "A lap siding panel.",
        "EA",
        [new UnitOfMeasure("EA", "Each", 1), new UnitOfMeasure("PK", "Pack of 2", 2), new UnitOfMeasure("CT", "Carton of 12", 12)],
        false,
        null,
        new Dictionary<string, string>());

    private static readonly ContractPrice Tiered = new(
        "HOMETOWN",
        "LAP-8-PINE",
        20.00m,
        18.00m,
        [new PriceBreak(10, 17.00m), new PriceBreak(50, 16.00m)]);

    [Fact]
    public void Below_the_first_break_the_contract_price_applies()
    {
        PriceQuote quote = PriceCalculator.Quote(Siding, Tiered, "EA", 9);

        quote.UnitPrice.ShouldBe(18.00m);
        quote.ExtendedPrice.ShouldBe(162.00m);
        quote.ListPrice.ShouldBe(20.00m);
        quote.Currency.ShouldBe("USD");
        quote.ProductId.ShouldBe("LAP-8-PINE");
        quote.Uom.ShouldBe("EA");
        quote.Qty.ShouldBe(9);
    }

    [Fact]
    public void A_quantity_exactly_on_a_break_gets_that_break()
    {
        PriceCalculator.Quote(Siding, Tiered, "EA", 10).UnitPrice.ShouldBe(17.00m);
        PriceCalculator.Quote(Siding, Tiered, "EA", 50).UnitPrice.ShouldBe(16.00m);
    }

    [Fact]
    public void A_quantity_between_breaks_gets_the_lower_break()
    {
        PriceCalculator.Quote(Siding, Tiered, "EA", 49).UnitPrice.ShouldBe(17.00m);
    }

    [Fact]
    public void Breaks_are_compared_in_base_units_not_in_the_requested_unit()
    {
        PriceQuote quote = PriceCalculator.Quote(Siding, Tiered, "CT", 1);

        quote.UnitPrice.ShouldBe(204.00m);
        quote.ExtendedPrice.ShouldBe(204.00m);
    }

    [Fact]
    public void Pack_and_carton_prices_scale_by_the_unit_factor()
    {
        PriceQuote pack = PriceCalculator.Quote(Siding, Tiered, "PK", 2);
        PriceQuote carton = PriceCalculator.Quote(Siding, Tiered, "CT", 5);

        pack.UnitPrice.ShouldBe(36.00m);
        pack.ListPrice.ShouldBe(40.00m);
        pack.ExtendedPrice.ShouldBe(72.00m);
        carton.UnitPrice.ShouldBe(192.00m);
        carton.ListPrice.ShouldBe(240.00m);
        carton.ExtendedPrice.ShouldBe(960.00m);
    }

    [Fact]
    public void Breaks_are_returned_for_display()
    {
        PriceCalculator.Quote(Siding, Tiered, "EA", 1).Breaks.ShouldBe(Tiered.Breaks);
    }

    [Fact]
    public void Unit_prices_round_half_to_even()
    {
        ContractPrice fractional = new("HOMETOWN", "LAP-8-PINE", 0.135m, 0.125m, []);

        PriceCalculator.Quote(Siding, fractional, "EA", 1).UnitPrice.ShouldBe(0.12m);
        PriceCalculator.Quote(Siding, fractional, "EA", 1).ListPrice.ShouldBe(0.14m);
    }

    [Fact]
    public void Extended_price_is_the_rounded_unit_price_times_the_quantity()
    {
        ContractPrice fractional = new("HOMETOWN", "LAP-8-PINE", 1.00m, 0.335m, []);

        PriceCalculator.Quote(Siding, fractional, "EA", 3).ExtendedPrice.ShouldBe(1.02m);
    }

    [Fact]
    public void A_quantity_below_one_is_rejected()
    {
        Should.Throw<ArgumentException>(() => PriceCalculator.Quote(Siding, Tiered, "EA", 0));
        Should.Throw<ArgumentException>(() => PriceCalculator.Quote(Siding, Tiered, "EA", -3));
    }

    [Fact]
    public void An_unknown_unit_is_rejected()
    {
        ArgumentException error = Should.Throw<ArgumentException>(() => PriceCalculator.Quote(Siding, Tiered, "BX", 1));

        error.Message.ShouldContain("BX");
    }

    [Fact]
    public void Two_customers_pay_different_prices_for_the_same_product()
    {
        SeedSnapshot seed = SeedData.Load();
        Product product = seed.Products.Single(item => item.Id == "LAP-8-PINE");
        ContractPrice Price(string customer) => seed.Prices.Single(price => price.ProductId == "LAP-8-PINE" && price.CustomerId == customer);

        PriceQuote hometown = PriceCalculator.Quote(product, Price("HOMETOWN"), "EA", 1);
        PriceQuote lakeside = PriceCalculator.Quote(product, Price("LAKESIDE"), "EA", 1);

        hometown.UnitPrice.ShouldBe(16.93m);
        lakeside.UnitPrice.ShouldBe(16.19m);
        hometown.ListPrice.ShouldBe(lakeside.ListPrice);
    }
}
