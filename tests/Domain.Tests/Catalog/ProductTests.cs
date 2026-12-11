using DealerQuoteToOrder.Domain.Catalog;

namespace DealerQuoteToOrder.Domain.Tests.Catalog;

public sealed class ProductTests
{
    private static Product Siding() => new(
        "LAP-8-PINE",
        "Lap Siding Panel",
        ProductCategory.Siding,
        "A lap siding panel.",
        "EA",
        [new UnitOfMeasure("EA", "Each", 1), new UnitOfMeasure("CT", "Carton of 12", 12)],
        false,
        null,
        new Dictionary<string, string> { ["color"] = "Pine" });

    [Fact]
    public void Unit_returns_the_matching_unit_of_measure()
    {
        Siding().Unit("CT").Factor.ShouldBe(12);
    }

    [Fact]
    public void Unit_throws_for_an_unknown_unit()
    {
        Should.Throw<KeyNotFoundException>(() => Siding().Unit("PK"));
    }

    [Fact]
    public void Sells_reports_whether_the_unit_is_offered()
    {
        Product product = Siding();

        product.Sells("EA").ShouldBeTrue();
        product.Sells("PK").ShouldBeFalse();
    }
}
