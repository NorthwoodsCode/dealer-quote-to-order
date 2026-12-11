using DealerQuoteToOrder.Domain.Catalog;
using DealerQuoteToOrder.Domain.Inventory;
using DealerQuoteToOrder.Domain.Pricing;
using DealerQuoteToOrder.Domain.Seed;

namespace DealerQuoteToOrder.Domain.Tests.Seed;

public sealed class CatalogSeedTests
{
    private static readonly string[] CustomerIds = ["HOMETOWN", "LAKESIDE", "BIGBOX"];
    private readonly SeedSnapshot seed = SeedData.Load();

    [Fact]
    public void Seeds_about_sixty_synthetic_products()
    {
        seed.Products.Count.ShouldBeInRange(55, 70);
    }

    [Fact]
    public void Seeds_sixty_four_products_including_the_three_agent_story_products()
    {
        seed.Products.Count.ShouldBe(64);
        seed.Products.Select(product => product.Id).ShouldContain("TRIMBD-1X4-WH");
        seed.Products.Select(product => product.Id).ShouldContain("TRIMBD-1X4-GR");
        seed.Products.Select(product => product.Id).ShouldContain("SEALANT-CLR");
    }

    [Theory]
    [InlineData("TRIMBD-1X4-WH", 14.50, 13.05, 12.47, 12.04, 120, 80, 200)]
    [InlineData("TRIMBD-1X4-GR", 16.90, 15.21, 14.53, 14.03, 60, 45, 90)]
    [InlineData("SEALANT-CLR", 9.80, 8.82, 8.43, 8.13, 300, 150, 400)]
    public void Agent_story_products_have_their_contract_prices_and_stock(
        string productId, double list, double hometown, double lakeside, double bigbox, int wi, int mn, int pa)
    {
        ContractPrice Price(string customer) => seed.Prices.Single(price => price.ProductId == productId && price.CustomerId == customer);

        Price("HOMETOWN").ListPrice.ShouldBe((decimal)list);
        Price("HOMETOWN").ContractUnitPrice.ShouldBe((decimal)hometown);
        Price("LAKESIDE").ContractUnitPrice.ShouldBe((decimal)lakeside);
        Price("BIGBOX").ContractUnitPrice.ShouldBe((decimal)bigbox);
        seed.Prices.Where(price => price.ProductId == productId).ShouldAllBe(price => price.Breaks.Count == 0);

        int Stock(string warehouse) => seed.Inventory.Single(level => level.ProductId == productId && level.WarehouseId == warehouse).Quantity;
        Stock("WI1").ShouldBe(wi);
        Stock("MN1").ShouldBe(mn);
        Stock("PA1").ShouldBe(pa);
    }

    [Fact]
    public void Agent_story_products_have_the_planned_units_and_categories()
    {
        Product white = seed.Products.Single(product => product.Id == "TRIMBD-1X4-WH");
        Product graphite = seed.Products.Single(product => product.Id == "TRIMBD-1X4-GR");
        Product sealant = seed.Products.Single(product => product.Id == "SEALANT-CLR");

        white.Category.ShouldBe(ProductCategory.Siding);
        white.Attributes["color"].ShouldBe("White");
        graphite.Attributes["color"].ShouldBe("Graphite");
        white.Unit("PK").Factor.ShouldBe(2);
        graphite.Unit("CT").Factor.ShouldBe(12);
        sealant.Category.ShouldBe(ProductCategory.Accessories);
        sealant.Sells("PK").ShouldBeFalse();
        sealant.Unit("CT").Factor.ShouldBe(12);
    }

    [Fact]
    public void Product_ids_are_unique_uppercase_and_fit_the_erp_item_field()
    {
        seed.Products.Select(product => product.Id).ShouldBeUnique();
        seed.Products.ShouldAllBe(product => product.Id.Length <= 15 && product.Id.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c) || c == '-'));
    }

    [Fact]
    public void Every_unit_scheme_is_valid()
    {
        foreach (Product product in seed.Products)
        {
            product.Units.Select(unit => unit.Uom).ShouldBeUnique(product.Id);
            product.Units.ShouldContain(unit => unit.Uom == product.BaseUom && unit.Factor == 1, product.Id);
            product.Units.ShouldAllBe(unit => unit.Uom == "EA" || unit.Uom == "PK" || unit.Uom == "CT");
        }
    }

    [Fact]
    public void Units_use_the_standard_factors()
    {
        List<UnitOfMeasure> units = seed.Products.SelectMany(product => product.Units).ToList();

        units.Where(unit => unit.Uom == "EA").ShouldAllBe(unit => unit.Factor == 1);
        units.Where(unit => unit.Uom == "PK").ShouldAllBe(unit => unit.Factor == 2);
        units.Where(unit => unit.Uom == "CT").ShouldAllBe(unit => unit.Factor == 12);
    }

    [Fact]
    public void Entry_door_system_is_the_only_configurable_product()
    {
        Product door = seed.Products.Single(product => product.Id == "ENTRY-DOOR-SYS");

        door.IsConfigurable.ShouldBeTrue();
        door.ConfiguratorModel.ShouldBe("entry-door");
        door.Category.ShouldBe(ProductCategory.EntryDoors);
        door.BaseUom.ShouldBe("EA");
        seed.Products.Count(product => product.IsConfigurable).ShouldBe(1);
    }

    [Fact]
    public void Stock_doors_siding_trim_and_accessories_are_all_present()
    {
        seed.Products.Count(product => product.Id.StartsWith("DR-", StringComparison.Ordinal)).ShouldBe(8);
        seed.Products.ShouldContain(product => product.Id == "DR-FG-32-80-HL");
        seed.Products.Count(product => product.Category == ProductCategory.Siding).ShouldBeGreaterThanOrEqualTo(8);
        seed.Products.Count(product => product.Category == ProductCategory.Trim).ShouldBeGreaterThanOrEqualTo(6);
        seed.Products.Where(product => product.Category == ProductCategory.Siding).ShouldAllBe(product => product.Sells("PK") && product.Sells("CT"));
        seed.Products.Single(product => product.Id == "CAULK-WHITE").Unit("CT").Factor.ShouldBe(12);
        seed.Products.Single(product => product.Id == "SCREW-DECK-PK").Unit("PK").Factor.ShouldBe(2);
    }

    [Fact]
    public void Every_product_has_a_name_and_a_one_sentence_description()
    {
        seed.Products.ShouldAllBe(product => product.Name.Length > 0 && product.Description.EndsWith('.'));
    }

    [Fact]
    public void Every_product_is_priced_for_every_customer()
    {
        foreach (Product product in seed.Products)
        {
            seed.Prices.Where(price => price.ProductId == product.Id).Select(price => price.CustomerId)
                .ShouldBe(CustomerIds, ignoreOrder: true, product.Id);
        }
    }

    [Fact]
    public void Entry_door_system_prices_match_the_spec()
    {
        ContractPrice Price(string customer) => seed.Prices.Single(price => price.ProductId == "ENTRY-DOOR-SYS" && price.CustomerId == customer);

        Price("HOMETOWN").ListPrice.ShouldBe(689.00m);
        Price("HOMETOWN").ContractUnitPrice.ShouldBe(634.00m);
        Price("LAKESIDE").ContractUnitPrice.ShouldBe(606.00m);
        Price("BIGBOX").ContractUnitPrice.ShouldBe(585.00m);
    }

    [Fact]
    public void Contract_prices_sit_under_list_and_breaks_descend()
    {
        foreach (ContractPrice price in seed.Prices)
        {
            price.ContractUnitPrice.ShouldBeLessThan(price.ListPrice);
            price.Breaks.Count.ShouldBeInRange(0, 3);
            price.Breaks.Select(priceBreak => priceBreak.MinQty).ToList().ShouldBe(price.Breaks.Select(priceBreak => priceBreak.MinQty).Order().ToList());
            price.Breaks.ShouldAllBe(priceBreak => priceBreak.UnitPrice < price.ContractUnitPrice);
        }
    }

    [Fact]
    public void Customers_have_different_break_structures_on_stocked_siding()
    {
        int Breaks(string customer) => seed.Prices.Single(price => price.ProductId == "LAP-8-PINE" && price.CustomerId == customer).Breaks.Count;

        Breaks("HOMETOWN").ShouldNotBe(Breaks("LAKESIDE"));
    }

    [Fact]
    public void Inventory_references_seeded_products_and_warehouses_and_skips_the_made_to_order_door()
    {
        HashSet<string> productIds = seed.Products.Select(product => product.Id).ToHashSet();
        HashSet<string> warehouseIds = seed.Warehouses.Select(warehouse => warehouse.Id).ToHashSet();

        seed.Inventory.ShouldAllBe(level => productIds.Contains(level.ProductId) && warehouseIds.Contains(level.WarehouseId));
        seed.Inventory.ShouldNotContain(level => level.ProductId == "ENTRY-DOOR-SYS");
        seed.Inventory.ShouldAllBe(level => level.Quantity >= 0);
    }

    [Fact]
    public void Inventory_includes_an_out_of_stock_product()
    {
        seed.Inventory.Where(level => level.ProductId == "DR-FG-32-80-HL").ShouldAllBe(level => level.Quantity == 0);
        seed.Inventory.Where(level => level.ProductId == "LAP-8-PINE").Sum(level => level.Quantity).ShouldBeGreaterThan(0);
    }

    [Fact]
    public void Every_seeded_price_break_starts_above_one_ascends_and_undercuts_the_contract_price()
    {
        foreach (ContractPrice price in seed.Prices)
        {
            price.ContractUnitPrice.ShouldBeGreaterThan(0m);
            price.ContractUnitPrice.ShouldBeLessThanOrEqualTo(price.ListPrice);
            price.Breaks.Select(priceBreak => priceBreak.MinQty).ShouldBeInOrder();
            price.Breaks.Select(priceBreak => priceBreak.MinQty).ShouldBeUnique();
            price.Breaks.ShouldAllBe(priceBreak => priceBreak.MinQty > 1 && priceBreak.UnitPrice > 0m && priceBreak.UnitPrice < price.ContractUnitPrice);
        }
    }

    [Fact]
    public void Validation_rejects_a_break_at_quantity_one()
    {
        ContractPrice broken = seed.Prices[0] with { Breaks = [new PriceBreak(1, seed.Prices[0].ContractUnitPrice - 0.01m)] };
        SeedSnapshot invalid = seed with { Prices = [broken, .. seed.Prices.Skip(1)] };

        Should.Throw<InvalidDataException>(() => SeedData.Validate(invalid)).Message.ShouldContain("ascend");
    }

    [Fact]
    public void Validation_rejects_breaks_that_do_not_ascend()
    {
        decimal contract = seed.Prices[0].ContractUnitPrice;
        ContractPrice broken = seed.Prices[0] with { Breaks = [new PriceBreak(24, contract - 0.02m), new PriceBreak(12, contract - 0.01m)] };
        SeedSnapshot invalid = seed with { Prices = [broken, .. seed.Prices.Skip(1)] };

        Should.Throw<InvalidDataException>(() => SeedData.Validate(invalid)).Message.ShouldContain("ascend");
    }

    [Fact]
    public void Validation_rejects_a_break_that_does_not_undercut_the_contract_price()
    {
        ContractPrice broken = seed.Prices[0] with { Breaks = [new PriceBreak(12, seed.Prices[0].ContractUnitPrice)] };
        SeedSnapshot invalid = seed with { Prices = [broken, .. seed.Prices.Skip(1)] };

        Should.Throw<InvalidDataException>(() => SeedData.Validate(invalid)).Message.ShouldContain("below the contract price");
    }

    [Fact]
    public void Validation_rejects_a_contract_price_above_list()
    {
        ContractPrice broken = seed.Prices[0] with { ContractUnitPrice = seed.Prices[0].ListPrice + 1m, Breaks = [] };
        SeedSnapshot invalid = seed with { Prices = [broken, .. seed.Prices.Skip(1)] };

        Should.Throw<InvalidDataException>(() => SeedData.Validate(invalid)).Message.ShouldContain("at most the list price");
    }

    [Fact]
    public void Validation_rejects_duplicate_product_ids()
    {
        SeedSnapshot invalid = seed with { Products = [.. seed.Products, seed.Products[0]] };

        Should.Throw<InvalidDataException>(() => SeedData.Validate(invalid)).Message.ShouldContain("more than once");
    }

    [Fact]
    public void Validation_rejects_a_unit_scheme_without_a_base_unit()
    {
        Product broken = seed.Products[1] with { Units = [new UnitOfMeasure("CT", "Carton of 12", 12)] };
        SeedSnapshot invalid = seed with { Products = [seed.Products[0], broken, .. seed.Products.Skip(2)] };

        Should.Throw<InvalidDataException>(() => SeedData.Validate(invalid)).Message.ShouldContain("base unit");
    }

    [Fact]
    public void Validation_rejects_duplicate_units_on_a_product()
    {
        Product broken = seed.Products[1] with { Units = [new UnitOfMeasure("EA", "Each", 1), new UnitOfMeasure("EA", "Each", 1)] };
        SeedSnapshot invalid = seed with { Products = [seed.Products[0], broken, .. seed.Products.Skip(2)] };

        Should.Throw<InvalidDataException>(() => SeedData.Validate(invalid)).Message.ShouldContain("more than once");
    }

    [Fact]
    public void Validation_rejects_a_price_for_an_unknown_product()
    {
        ContractPrice stray = seed.Prices[0] with { ProductId = "NO-SUCH-SKU" };
        SeedSnapshot invalid = seed with { Prices = [.. seed.Prices, stray] };

        Should.Throw<InvalidDataException>(() => SeedData.Validate(invalid)).Message.ShouldContain("NO-SUCH-SKU");
    }

    [Fact]
    public void Validation_rejects_a_price_for_an_unknown_customer()
    {
        ContractPrice stray = seed.Prices[0] with { CustomerId = "NOBODY" };
        SeedSnapshot invalid = seed with { Prices = [.. seed.Prices, stray] };

        Should.Throw<InvalidDataException>(() => SeedData.Validate(invalid)).Message.ShouldContain("NOBODY");
    }

    [Fact]
    public void Validation_rejects_a_product_missing_a_customer_price()
    {
        SeedSnapshot invalid = seed with { Prices = seed.Prices.Skip(1).ToList() };

        Should.Throw<InvalidDataException>(() => SeedData.Validate(invalid)).Message.ShouldContain("no price");
    }

    [Fact]
    public void Validation_rejects_inventory_for_an_unknown_product_or_warehouse()
    {
        SeedSnapshot badProduct = seed with { Inventory = [.. seed.Inventory, new StockLevel("NO-SUCH-SKU", "WI1", 5)] };
        SeedSnapshot badWarehouse = seed with { Inventory = [.. seed.Inventory, new StockLevel("LAP-8-PINE", "ZZ9", 5)] };

        Should.Throw<InvalidDataException>(() => SeedData.Validate(badProduct)).Message.ShouldContain("NO-SUCH-SKU");
        Should.Throw<InvalidDataException>(() => SeedData.Validate(badWarehouse)).Message.ShouldContain("ZZ9");
    }
}
