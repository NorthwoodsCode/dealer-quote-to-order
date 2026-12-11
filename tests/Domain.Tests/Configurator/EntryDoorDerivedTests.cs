using DealerQuoteToOrder.Domain.Configurator;
using static DealerQuoteToOrder.Domain.Tests.Configurator.EntryDoorTestSupport;

namespace DealerQuoteToOrder.Domain.Tests.Configurator;

public sealed class EntryDoorDerivedTests
{
    [Fact]
    public void Default_door_derives_unit_and_rough_opening_sizes()
    {
        ConfigurationResult result = Validate();

        result.Derived["unitWidthIn"].ShouldBe("38");
        result.Derived["unitHeightIn"].ShouldBe("82.25");
        result.Derived["roughOpeningWidthIn"].ShouldBe("38.5");
        result.Derived["roughOpeningHeightIn"].ShouldBe("82.75");
        result.Derived["slabSku"].ShouldBe("SLAB-ST-36-80");
        result.Derived["unitLabel"].ShouldBe("36 x 80 steel, right-hand inswing");
        result.Derived.Count.ShouldBe(6);
    }

    [Fact]
    public void DV_UNIT_WIDTH_adds_both_sidelites_and_mullions()
    {
        ConfigurationResult result = Validate(("sidelites", "both"), ("sideliteWidth", "14"), ("transom", "yes"));

        result.Derived["unitWidthIn"].ShouldBe("68.5");
    }

    [Fact]
    public void DV_UNIT_WIDTH_adds_one_sidelite_for_left_or_right()
    {
        Validate(("sidelites", "left"), ("sideliteWidth", "12")).Derived["unitWidthIn"].ShouldBe("51.25");
        Validate(("sidelites", "right"), ("sideliteWidth", "14")).Derived["unitWidthIn"].ShouldBe("53.25");
    }

    [Fact]
    public void DV_UNIT_HEIGHT_adds_the_transom_height()
    {
        ConfigurationResult result = Validate(("sidelites", "both"), ("sideliteWidth", "14"), ("transom", "yes"));

        result.Derived["unitHeightIn"].ShouldBe("96.25");
    }

    [Fact]
    public void DV_ROUGH_OPENING_adds_the_margin_to_the_unit_size()
    {
        ConfigurationResult result = Validate(("sidelites", "both"), ("sideliteWidth", "14"), ("transom", "yes"));

        result.Derived["roughOpeningWidthIn"].ShouldBe("69");
        result.Derived["roughOpeningHeightIn"].ShouldBe("96.75");
    }

    [Fact]
    public void A_30_wide_96_high_door_derives_its_sizes_sku_and_label()
    {
        ConfigurationResult result = Validate(("slabWidth", "30"), ("height", "96"));

        result.Derived["unitWidthIn"].ShouldBe("32");
        result.Derived["unitHeightIn"].ShouldBe("98.25");
        result.Derived["roughOpeningWidthIn"].ShouldBe("32.5");
        result.Derived["roughOpeningHeightIn"].ShouldBe("98.75");
        result.Derived["slabSku"].ShouldBe("SLAB-ST-30-96");
        result.Derived["unitLabel"].ShouldBe("30 x 96 steel, right-hand inswing");
    }

    [Fact]
    public void Fiberglass_left_hand_outswing_door_uses_the_fiberglass_slab_and_label()
    {
        ConfigurationResult result = Validate(("material", "fiberglass"), ("handing", "left"), ("swing", "outswing"), ("slabWidth", "34"));

        result.Derived["slabSku"].ShouldBe("SLAB-FG-34-80");
        result.Derived["unitLabel"].ShouldBe("34 x 80 fiberglass, left-hand outswing");
    }
}
