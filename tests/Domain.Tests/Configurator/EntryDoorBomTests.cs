using DealerQuoteToOrder.Domain.Configurator;
using DealerQuoteToOrder.Domain.Pricing;
using DealerQuoteToOrder.Domain.Seed;
using static DealerQuoteToOrder.Domain.Tests.Configurator.EntryDoorTestSupport;

namespace DealerQuoteToOrder.Domain.Tests.Configurator;

public sealed class EntryDoorBomTests
{
    [Fact]
    public void Default_door_bill_of_materials()
    {
        Bom(Validate()).ShouldBe(
            [
                ("SLAB-ST-36-80", 1),
                ("FRAME-4916", 1),
                ("HINGE-STD-3", 1),
                ("BORE-SGL", 1),
                ("BRICKMOLD-SET", 1),
                ("WSTRIP-SET", 1),
                ("SILL-ADJ", 1),
            ],
            ignoreOrder: true);
    }

    [Fact]
    public void Fully_loaded_door_bill_of_materials()
    {
        ConfigurationResult result = Validate(
            ("material", "fiberglass"),
            ("slabWidth", "34"),
            ("glass", "halfLite"),
            ("sidelites", "both"),
            ("sideliteWidth", "14"),
            ("transom", "yes"),
            ("jambDepth", "6.5625"),
            ("bore", "double"),
            ("finish", "painted"));

        Bom(result).ShouldBe(
            [
                ("SLAB-FG-34-80", 1),
                ("FRAME-6916", 1),
                ("HINGE-STD-3", 1),
                ("BORE-DBL", 1),
                ("GLS-HALF", 1),
                ("SIDELITE-14", 2),
                ("TRANSOM-14", 1),
                ("BRICKMOLD-SET", 1),
                ("FINISH-PAINT", 1),
                ("WSTRIP-SET", 1),
                ("SILL-ADJ", 1),
            ],
            ignoreOrder: true);
        result.Bom.ShouldAllBe(line => line.Description.Length > 0);
    }

    [Fact]
    public void Fire_rated_door_without_brick_mold_bill_of_materials()
    {
        ConfigurationResult result = ValidateFire(("height", "96"), ("glass", "halfLite"), ("brickMold", "no"));

        Bom(result).ShouldBe(
            [
                ("SLAB-ST-36-96", 1),
                ("FRAME-4916", 1),
                ("HINGE-SPR-3", 1),
                ("BORE-SGL", 1),
                ("GLS-HALF", 1),
                ("FIRE-20-KIT", 1),
                ("WSTRIP-SET", 1),
                ("SILL-ADJ", 1),
            ],
            ignoreOrder: true);
    }

    [Fact]
    public void Single_sidelite_uses_quantity_one_and_stain_and_full_and_decorative_glass_pick_their_skus()
    {
        Bom(Validate(("sidelites", "left"), ("sideliteWidth", "12"))).ShouldContain(("SIDELITE-12", 1));
        Bom(Validate(("glass", "fullLite"))).ShouldContain(("GLS-FULL", 1));
        Bom(Validate(("glass", "decorative"))).ShouldContain(("GLS-DECOR", 1));
        Bom(Validate(("finish", "stained"), ("material", "fiberglass"))).ShouldContain(("FINISH-STAIN", 1));
    }

    [Fact]
    public void Every_emitted_sku_is_in_the_bom_catalog()
    {
        ConfigurationResult result = Validate(("material", "fiberglass"), ("glass", "decorative"), ("sidelites", "both"), ("sideliteWidth", "12"));

        result.Bom.ShouldAllBe(line => EntryDoorModel.BomCatalog.Contains(line.Sku));
    }

    [Fact]
    public void Every_bom_catalog_sku_is_a_catalog_accessory()
    {
        SeedSnapshot seed = SeedData.Load();
        HashSet<string> productIds = seed.Products.Select(product => product.Id).ToHashSet();

        EntryDoorModel.BomCatalog.ShouldAllBe(sku => productIds.Contains(sku));
    }

    [Fact]
    public void Seed_validation_rejects_a_catalog_missing_a_bom_sku()
    {
        SeedSnapshot seed = SeedData.Load();
        SeedSnapshot invalid = seed with
        {
            Products = seed.Products.Where(product => product.Id != "FIRE-20-KIT").ToList(),
            Prices = seed.Prices.Where(price => price.ProductId != "FIRE-20-KIT").ToList(),
            Inventory = seed.Inventory.Where(level => level.ProductId != "FIRE-20-KIT").ToList(),
        };

        Should.Throw<InvalidDataException>(() => SeedData.Validate(invalid)).Message.ShouldContain("FIRE-20-KIT");
    }

    [Fact]
    public void Configured_price_is_the_contract_base_plus_the_adders()
    {
        ConfigurationResult result = Validate(("material", "fiberglass"), ("transom", "yes"));

        ConfiguredPrice price = ConfiguredPricing.Compose(result, 689.00m, 634.00m);

        price.Base.ShouldBe(689.00m);
        price.ContractAdjustment.ShouldBe(-55.00m);
        price.Adders.ShouldBe(result.Adders);
        price.Total.ShouldBe(634.00m + 180.00m + 190.00m);
    }

    [Fact]
    public void Configured_price_of_the_default_door_is_the_contract_price()
    {
        ConfiguredPrice price = ConfiguredPricing.Compose(Validate(), 689.00m, 606.00m);

        price.Total.ShouldBe(606.00m);
        price.Adders.ShouldBeEmpty();
        price.ContractAdjustment.ShouldBe(-83.00m);
    }

    [Fact]
    public void A_contract_above_list_yields_a_positive_adjustment()
    {
        ConfiguredPricing.Compose(Validate(), 100.00m, 110.00m).ContractAdjustment.ShouldBe(10.00m);
    }
}
