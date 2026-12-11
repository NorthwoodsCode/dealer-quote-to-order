using DealerQuoteToOrder.Domain.Configurator;

namespace DealerQuoteToOrder.Domain.Tests.Configurator;

public sealed class EntryDoorSchemaTests
{
    private readonly ConfiguratorSchema schema = EntryDoorTestSupport.Model.Schema;

    [Fact]
    public void Identifies_the_model_and_its_base_product()
    {
        EntryDoorTestSupport.Model.Model.ShouldBe("entry-door");
        schema.Model.ShouldBe("entry-door");
        schema.BaseProductId.ShouldBe("ENTRY-DOOR-SYS");
        schema.Name.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public void Lists_the_fifteen_options_in_order()
    {
        schema.Options.Select(option => option.Id).ToList().ShouldBe(
        [
            "material", "slabWidth", "height", "handing", "swing", "glass", "sidelites", "sideliteWidth",
            "transom", "jambDepth", "bore", "hingeType", "finish", "brickMold", "fireRating",
        ]);
    }

    [Theory]
    [InlineData("material", "steel,fiberglass")]
    [InlineData("slabWidth", "36,30,32,34")]
    [InlineData("height", "80,96")]
    [InlineData("handing", "right,left")]
    [InlineData("swing", "inswing,outswing")]
    [InlineData("glass", "none,halfLite,fullLite,decorative")]
    [InlineData("sidelites", "none,left,right,both")]
    [InlineData("sideliteWidth", "none,12,14")]
    [InlineData("transom", "no,yes")]
    [InlineData("jambDepth", "4.5625,6.5625")]
    [InlineData("bore", "single,double")]
    [InlineData("hingeType", "standard,spring")]
    [InlineData("finish", "primed,painted,stained")]
    [InlineData("brickMold", "yes,no")]
    [InlineData("fireRating", "none,20min")]
    public void Each_option_offers_its_values_and_defaults_to_the_first(string optionId, string values)
    {
        OptionDefinition option = schema.Options.Single(candidate => candidate.Id == optionId);

        option.Values.Select(value => value.Value).ToList().ShouldBe(values.Split(','));
        option.DefaultValue.ShouldBe(values.Split(',')[0]);
        option.Label.ShouldNotBeNullOrWhiteSpace();
        option.Values.ShouldAllBe(value => value.Label.Length > 0);
    }

    [Fact]
    public void Jamb_depths_are_labelled_in_fractions()
    {
        OptionDefinition jamb = schema.Options.Single(option => option.Id == "jambDepth");

        jamb.Values.Select(value => value.Label).ToList().ShouldBe(["4-9/16\"", "6-9/16\""]);
    }

    [Fact]
    public void Lists_every_rule_exactly_once_with_the_right_kind()
    {
        Dictionary<string, RuleKind> expected = new()
        {
            ["EX-FIRE-GLASS"] = RuleKind.Excludes,
            ["EX-STAIN-STEEL"] = RuleKind.Excludes,
            ["EX-FIRE-SIDELITES"] = RuleKind.Excludes,
            ["EX-FIRE-TRANSOM"] = RuleKind.Excludes,
            ["EX-DECOR-30"] = RuleKind.Excludes,
            ["RQ-FIRE-STEEL"] = RuleKind.Requires,
            ["RQ-FIRE-SPRING"] = RuleKind.Requires,
            ["RQ-TRANSOM-80"] = RuleKind.Requires,
            ["RQ-SIDELITE-WIDTH"] = RuleKind.Requires,
            ["RQ-SPRING-STEEL"] = RuleKind.Requires,
            ["DV-UNIT-WIDTH"] = RuleKind.Derived,
            ["DV-UNIT-HEIGHT"] = RuleKind.Derived,
            ["DV-ROUGH-OPENING"] = RuleKind.Derived,
            ["AD-MATERIAL"] = RuleKind.Adder,
            ["AD-WIDTH"] = RuleKind.Adder,
            ["AD-HEIGHT"] = RuleKind.Adder,
            ["AD-GLASS"] = RuleKind.Adder,
            ["AD-SIDELITES"] = RuleKind.Adder,
            ["AD-TRANSOM"] = RuleKind.Adder,
            ["AD-JAMB"] = RuleKind.Adder,
            ["AD-BORE"] = RuleKind.Adder,
            ["AD-HINGE"] = RuleKind.Adder,
            ["AD-FINISH"] = RuleKind.Adder,
            ["AD-BRICKMOLD"] = RuleKind.Adder,
            ["AD-FIRE"] = RuleKind.Adder,
        };

        schema.Rules.Select(rule => rule.Id).ShouldBeUnique();
        schema.Rules.ToDictionary(rule => rule.Id, rule => rule.Kind).ShouldBe(expected, ignoreOrder: true);
        schema.Rules.ShouldAllBe(rule => rule.Description.Length > 0);
    }

    [Fact]
    public void Exposes_the_six_derivation_constants()
    {
        schema.Constants.ShouldBe(
            new Dictionary<string, decimal>
            {
                ["jambAllowanceIn"] = 2.0m,
                ["mullionIn"] = 1.25m,
                ["thresholdIn"] = 1.5m,
                ["headJambIn"] = 0.75m,
                ["transomHeightIn"] = 14m,
                ["roughOpeningMarginIn"] = 0.5m,
            },
            ignoreOrder: true);
    }

    [Fact]
    public void Bom_catalog_lists_every_emittable_sku_within_the_erp_field_width()
    {
        EntryDoorModel.BomCatalog.ShouldBeUnique();
        EntryDoorModel.BomCatalog.Count.ShouldBe(34);
        EntryDoorModel.BomCatalog.ShouldAllBe(sku => sku.Length <= 15);
        EntryDoorModel.BomCatalog.ShouldContain("SLAB-ST-30-80");
        EntryDoorModel.BomCatalog.ShouldContain("SLAB-FG-36-96");
        EntryDoorModel.BomCatalog.ShouldContain("FIRE-20-KIT");
    }

    [Fact]
    public void Registry_finds_the_entry_door_model_only()
    {
        ConfigurableModels.All.Select(model => model.Model).ToList().ShouldBe(["entry-door"]);
        ConfigurableModels.TryGet("entry-door", out IConfigurableModel? found).ShouldBeTrue();
        found!.Schema.BaseProductId.ShouldBe("ENTRY-DOOR-SYS");
        ConfigurableModels.TryGet("garage-door", out _).ShouldBeFalse();
    }
}
