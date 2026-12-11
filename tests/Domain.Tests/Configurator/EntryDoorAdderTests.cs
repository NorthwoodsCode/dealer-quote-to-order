using DealerQuoteToOrder.Domain.Configurator;
using static DealerQuoteToOrder.Domain.Tests.Configurator.EntryDoorTestSupport;

namespace DealerQuoteToOrder.Domain.Tests.Configurator;

public sealed class EntryDoorAdderTests
{
    private static decimal AmountOf(ConfigurationResult result, string ruleId) =>
        result.Adders.Single(adder => adder.RuleId == ruleId).Amount;

    [Fact]
    public void Default_configuration_has_no_adders_and_the_base_lead_time()
    {
        ConfigurationResult result = Validate();

        result.Adders.ShouldBeEmpty();
        result.LeadTimeDays.ShouldBe(10);
    }

    [Fact]
    public void AD_MATERIAL_adds_for_fiberglass()
    {
        ConfigurationResult result = Validate(("material", "fiberglass"));

        AmountOf(result, "AD-MATERIAL").ShouldBe(180.00m);
        result.LeadTimeDays.ShouldBe(10);
    }

    [Fact]
    public void AD_WIDTH_adds_for_a_34_inch_slab()
    {
        AmountOf(Validate(("slabWidth", "34")), "AD-WIDTH").ShouldBe(15.00m);
    }

    [Theory]
    [InlineData("30")]
    [InlineData("32")]
    [InlineData("36")]
    public void AD_WIDTH_adds_nothing_for_the_other_widths(string width)
    {
        Validate(("slabWidth", width)).Adders.ShouldBeEmpty();
    }

    [Fact]
    public void AD_SIDELITES_label_does_not_name_a_width_that_was_not_chosen()
    {
        ConfigurationResult result = Validate(("sidelites", "both"));

        result.Valid.ShouldBeFalse();
        PriceAdder adder = result.Adders.Single(adder => adder.RuleId == "AD-SIDELITES");
        adder.Label.ShouldBe("2 x sidelite");
        adder.Amount.ShouldBe(420.00m);
    }

    [Fact]
    public void AD_HEIGHT_adds_for_96_inches_and_two_days()
    {
        ConfigurationResult result = Validate(("height", "96"));

        AmountOf(result, "AD-HEIGHT").ShouldBe(90.00m);
        result.LeadTimeDays.ShouldBe(12);
    }

    [Theory]
    [InlineData("halfLite", 95.00, 10)]
    [InlineData("fullLite", 140.00, 10)]
    [InlineData("decorative", 260.00, 13)]
    public void AD_GLASS_adds_by_glass_style_and_lead_time(string glass, double amount, int leadTime)
    {
        ConfigurationResult result = Validate(("glass", glass));

        AmountOf(result, "AD-GLASS").ShouldBe((decimal)amount);
        result.LeadTimeDays.ShouldBe(leadTime);
    }

    [Theory]
    [InlineData("left", "12", 210.00)]
    [InlineData("right", "14", 230.00)]
    [InlineData("both", "12", 420.00)]
    [InlineData("both", "14", 460.00)]
    public void AD_SIDELITES_adds_per_sidelite_and_for_the_wider_panel(string sidelites, string width, double amount)
    {
        ConfigurationResult result = Validate(("sidelites", sidelites), ("sideliteWidth", width));

        AmountOf(result, "AD-SIDELITES").ShouldBe((decimal)amount);
        result.LeadTimeDays.ShouldBe(10);
    }

    [Fact]
    public void AD_TRANSOM_adds_and_extends_the_lead_time_by_two_days()
    {
        ConfigurationResult result = Validate(("transom", "yes"));

        AmountOf(result, "AD-TRANSOM").ShouldBe(190.00m);
        result.LeadTimeDays.ShouldBe(12);
    }

    [Fact]
    public void AD_JAMB_adds_for_the_deeper_jamb()
    {
        ConfigurationResult result = Validate(("jambDepth", "6.5625"));

        AmountOf(result, "AD-JAMB").ShouldBe(45.00m);
        result.LeadTimeDays.ShouldBe(10);
    }

    [Fact]
    public void AD_BORE_adds_for_a_double_bore()
    {
        AmountOf(Validate(("bore", "double")), "AD-BORE").ShouldBe(35.00m);
    }

    [Fact]
    public void AD_HINGE_adds_for_spring_hinges()
    {
        AmountOf(Validate(("hingeType", "spring")), "AD-HINGE").ShouldBe(60.00m);
    }

    [Fact]
    public void AD_FINISH_adds_for_paint_with_three_extra_days()
    {
        ConfigurationResult result = Validate(("finish", "painted"));

        AmountOf(result, "AD-FINISH").ShouldBe(120.00m);
        result.LeadTimeDays.ShouldBe(13);
    }

    [Fact]
    public void AD_FINISH_adds_for_stain_with_five_extra_days()
    {
        ConfigurationResult result = Validate(("finish", "stained"), ("material", "fiberglass"));

        AmountOf(result, "AD-FINISH").ShouldBe(160.00m);
        result.LeadTimeDays.ShouldBe(15);
    }

    [Fact]
    public void AD_BRICKMOLD_adds_nothing_either_way()
    {
        ConfigurationResult without = Validate(("brickMold", "no"));

        without.Adders.ShouldBeEmpty();
        without.LeadTimeDays.ShouldBe(10);
        Validate(("brickMold", "yes")).Adders.ShouldBeEmpty();
    }

    [Fact]
    public void AD_FIRE_adds_for_a_fire_rating_and_seven_extra_days()
    {
        ConfigurationResult result = ValidateFire();

        AmountOf(result, "AD-FIRE").ShouldBe(150.00m);
        result.LeadTimeDays.ShouldBe(17);
    }

    [Fact]
    public void Adders_carry_a_label()
    {
        Validate(("transom", "yes")).Adders.ShouldAllBe(adder => adder.Label.Length > 0);
    }

    [Fact]
    public void A_fully_loaded_valid_configuration_totals_all_adders_and_lead_time()
    {
        ConfigurationResult result = Validate(
            ("material", "fiberglass"),
            ("slabWidth", "34"),
            ("handing", "left"),
            ("swing", "outswing"),
            ("glass", "halfLite"),
            ("sidelites", "both"),
            ("sideliteWidth", "14"),
            ("transom", "yes"),
            ("jambDepth", "6.5625"),
            ("bore", "double"),
            ("finish", "painted"));

        result.Valid.ShouldBeTrue();
        result.Adders.Count.ShouldBe(8);
        result.Adders.Sum(adder => adder.Amount).ShouldBe(1140.00m);
        result.LeadTimeDays.ShouldBe(15);
    }

    [Fact]
    public void A_fire_rated_96_inch_steel_door_totals_its_adders_and_lead_time()
    {
        ConfigurationResult result = ValidateFire(("height", "96"), ("glass", "halfLite"));

        result.Valid.ShouldBeTrue();
        result.Adders.Sum(adder => adder.Amount).ShouldBe(395.00m);
        result.LeadTimeDays.ShouldBe(19);
    }
}
