using DealerQuoteToOrder.Domain.Configurator;
using static DealerQuoteToOrder.Domain.Tests.Configurator.EntryDoorTestSupport;

namespace DealerQuoteToOrder.Domain.Tests.Configurator;

public sealed class EntryDoorConstraintTests
{
    private static void ShouldViolateOnly(ConfigurationResult result, string ruleId, string message, params string[] optionIds)
    {
        result.Valid.ShouldBeFalse();
        RuleIds(result).ShouldBe([ruleId]);
        Violation violation = result.Violations.Single();
        violation.Message.ShouldBe(message);
        violation.OptionIds.ToList().ShouldBe(optionIds);
    }

    [Fact]
    public void Default_configuration_is_valid()
    {
        ConfigurationResult result = Validate();

        result.Valid.ShouldBeTrue();
        result.Violations.ShouldBeEmpty();
        result.Model.ShouldBe("entry-door");
    }

    [Fact]
    public void Fire_rated_steel_door_with_spring_hinges_and_half_lite_is_valid()
    {
        ValidateFire(("glass", "halfLite")).Valid.ShouldBeTrue();
    }

    [Theory]
    [InlineData("fullLite")]
    [InlineData("decorative")]
    public void EX_FIRE_GLASS_rejects_full_and_decorative_glass_on_a_fire_rated_unit(string glass)
    {
        ShouldViolateOnly(
            ValidateFire(("glass", glass)),
            "EX-FIRE-GLASS",
            "A 20-minute fire rating cannot be combined with full-lite or decorative glass.",
            "fireRating",
            "glass");
    }

    [Fact]
    public void EX_FIRE_GLASS_allows_full_lite_without_a_fire_rating()
    {
        Validate(("glass", "fullLite")).Valid.ShouldBeTrue();
    }

    [Fact]
    public void EX_STAIN_STEEL_rejects_a_stained_steel_slab()
    {
        ShouldViolateOnly(
            Validate(("finish", "stained")),
            "EX-STAIN-STEEL",
            "A stained finish is only available on fiberglass.",
            "finish",
            "material");
    }

    [Fact]
    public void EX_STAIN_STEEL_allows_a_stained_fiberglass_slab()
    {
        Validate(("finish", "stained"), ("material", "fiberglass")).Valid.ShouldBeTrue();
    }

    [Fact]
    public void EX_FIRE_SIDELITES_rejects_sidelites_on_a_fire_rated_unit()
    {
        ShouldViolateOnly(
            ValidateFire(("sidelites", "left"), ("sideliteWidth", "12")),
            "EX-FIRE-SIDELITES",
            "Fire-rated units ship as a single door. Remove the sidelites.",
            "fireRating",
            "sidelites");
    }

    [Fact]
    public void EX_FIRE_SIDELITES_allows_sidelites_without_a_fire_rating()
    {
        Validate(("sidelites", "both"), ("sideliteWidth", "12")).Valid.ShouldBeTrue();
    }

    [Fact]
    public void EX_FIRE_TRANSOM_rejects_a_transom_on_a_fire_rated_unit()
    {
        ShouldViolateOnly(
            ValidateFire(("transom", "yes")),
            "EX-FIRE-TRANSOM",
            "Fire-rated units cannot take a transom.",
            "fireRating",
            "transom");
    }

    [Fact]
    public void EX_FIRE_TRANSOM_allows_a_transom_without_a_fire_rating()
    {
        Validate(("transom", "yes")).Valid.ShouldBeTrue();
    }

    [Fact]
    public void EX_DECOR_30_rejects_decorative_glass_on_a_30_inch_slab()
    {
        ShouldViolateOnly(
            Validate(("glass", "decorative"), ("slabWidth", "30")),
            "EX-DECOR-30",
            "Decorative glass needs a 32-inch or wider slab.",
            "glass",
            "slabWidth");
    }

    [Fact]
    public void EX_DECOR_30_allows_decorative_glass_on_a_32_inch_slab()
    {
        Validate(("glass", "decorative"), ("slabWidth", "32")).Valid.ShouldBeTrue();
    }

    [Fact]
    public void RQ_FIRE_STEEL_requires_a_steel_slab_for_a_fire_rating()
    {
        ConfigurationResult result = Validate(("fireRating", "20min"), ("material", "fiberglass"), ("hingeType", "spring"));

        RuleIds(result).ShouldBe(["RQ-FIRE-STEEL", "RQ-SPRING-STEEL"]);
        Violation violation = result.Violations.Single(item => item.RuleId == "RQ-FIRE-STEEL");
        violation.Message.ShouldBe("A 20-minute fire rating requires a steel slab.");
        violation.OptionIds.ToList().ShouldBe(["fireRating", "material"]);
    }

    [Fact]
    public void RQ_FIRE_STEEL_is_satisfied_by_a_steel_slab()
    {
        RuleIds(ValidateFire()).ShouldNotContain("RQ-FIRE-STEEL");
    }

    [Fact]
    public void RQ_FIRE_SPRING_requires_spring_hinges_for_a_fire_rating()
    {
        ShouldViolateOnly(
            Validate(("fireRating", "20min")),
            "RQ-FIRE-SPRING",
            "A 20-minute fire rating requires spring hinges.",
            "fireRating",
            "hingeType");
    }

    [Fact]
    public void RQ_FIRE_SPRING_is_satisfied_by_spring_hinges()
    {
        RuleIds(ValidateFire()).ShouldNotContain("RQ-FIRE-SPRING");
    }

    [Fact]
    public void RQ_TRANSOM_80_requires_the_80_inch_height()
    {
        ShouldViolateOnly(
            Validate(("transom", "yes"), ("height", "96")),
            "RQ-TRANSOM-80",
            "A transom fits the 80-inch height only.",
            "transom",
            "height");
    }

    [Fact]
    public void RQ_TRANSOM_80_allows_a_96_inch_door_without_a_transom()
    {
        Validate(("height", "96")).Valid.ShouldBeTrue();
    }

    [Fact]
    public void RQ_SIDELITE_WIDTH_requires_a_width_when_sidelites_are_selected()
    {
        ShouldViolateOnly(
            Validate(("sidelites", "left")),
            "RQ-SIDELITE-WIDTH",
            "Choose a sidelite width.",
            "sidelites",
            "sideliteWidth");
    }

    [Fact]
    public void RQ_SIDELITE_WIDTH_rejects_a_width_without_sidelites()
    {
        ShouldViolateOnly(
            Validate(("sideliteWidth", "12")),
            "RQ-SIDELITE-WIDTH",
            "Sidelite width applies only when sidelites are selected.",
            "sidelites",
            "sideliteWidth");
    }

    [Fact]
    public void RQ_SIDELITE_WIDTH_is_satisfied_by_matching_selections()
    {
        Validate(("sidelites", "right"), ("sideliteWidth", "14")).Valid.ShouldBeTrue();
    }

    [Fact]
    public void RQ_SPRING_STEEL_requires_a_steel_slab_for_spring_hinges()
    {
        ShouldViolateOnly(
            Validate(("hingeType", "spring"), ("material", "fiberglass")),
            "RQ-SPRING-STEEL",
            "Spring hinges are fitted to steel slabs only.",
            "hingeType",
            "material");
    }

    [Fact]
    public void RQ_SPRING_STEEL_allows_spring_hinges_on_steel()
    {
        Validate(("hingeType", "spring")).Valid.ShouldBeTrue();
    }

    [Fact]
    public void Several_violations_are_reported_together_in_rule_order()
    {
        ConfigurationResult result = Validate(("fireRating", "20min"), ("glass", "decorative"), ("transom", "yes"), ("height", "96"));

        RuleIds(result).ShouldBe(["EX-FIRE-GLASS", "EX-FIRE-TRANSOM", "RQ-FIRE-SPRING", "RQ-TRANSOM-80"]);
        result.Valid.ShouldBeFalse();
    }

    [Fact]
    public void Derived_values_adders_and_bom_are_still_computed_when_invalid()
    {
        ConfigurationResult result = Validate(("transom", "yes"), ("height", "96"));

        result.Valid.ShouldBeFalse();
        result.Derived["unitHeightIn"].ShouldBe("112.25");
        result.Adders.ShouldContain(adder => adder.RuleId == "AD-TRANSOM");
        result.Bom.ShouldContain(line => line.Sku == "TRANSOM-14");
    }

    [Fact]
    public void An_unknown_option_value_yields_an_OPTION_violation_and_the_default_is_used()
    {
        ConfigurationResult result = Validate(("material", "wood"));

        result.Valid.ShouldBeFalse();
        Violation violation = result.Violations.Single();
        violation.RuleId.ShouldBe("OPTION");
        violation.OptionIds.ToList().ShouldBe(["material"]);
        violation.Message.ShouldContain("wood");
        violation.Message.ShouldContain("material");
        result.Derived["slabSku"].ShouldBe("SLAB-ST-36-80");
    }

    [Fact]
    public void An_unknown_option_id_yields_an_OPTION_violation()
    {
        ConfigurationResult result = Validate(("colour", "red"));

        result.Valid.ShouldBeFalse();
        Violation violation = result.Violations.Single();
        violation.RuleId.ShouldBe("OPTION");
        violation.OptionIds.ToList().ShouldBe(["colour"]);
        violation.Message.ShouldContain("colour");
    }

    [Fact]
    public void Missing_options_fall_back_to_their_defaults()
    {
        ConfigurationResult partial = Validate(("handing", "left"));
        ConfigurationResult explicitDefaults = Validate(
            ("handing", "left"), ("material", "steel"), ("slabWidth", "36"), ("height", "80"), ("swing", "inswing"));

        partial.Valid.ShouldBeTrue();
        partial.Derived.ShouldBe(explicitDefaults.Derived, ignoreOrder: true);
        partial.Derived["unitLabel"].ShouldBe("36 x 80 steel, left-hand inswing");
    }
}
