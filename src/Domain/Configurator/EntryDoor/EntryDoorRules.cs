using System.Globalization;

namespace DealerQuoteToOrder.Domain.Configurator;

/// <summary>Every rule of the entry door model, in evaluation order.</summary>
internal static class EntryDoorRules
{
    public const decimal JambAllowanceIn = 2.0m;
    public const decimal MullionIn = 1.25m;
    public const decimal ThresholdIn = 1.5m;
    public const decimal HeadJambIn = 0.75m;
    public const decimal TransomHeightIn = 14m;
    public const decimal RoughOpeningMarginIn = 0.5m;

    public static IReadOnlyList<IRule> All { get; } =
    [
        new ExcludesRule(
            "EX-FIRE-GLASS",
            "A 20-minute fire rating excludes full-lite and decorative glass.",
            new RuleClause(
                s => s["fireRating"] == "20min" && s["glass"] is "fullLite" or "decorative",
                "A 20-minute fire rating cannot be combined with full-lite or decorative glass.",
                "fireRating",
                "glass")),
        new ExcludesRule(
            "EX-STAIN-STEEL",
            "A stained finish excludes a steel slab.",
            new RuleClause(
                s => s["finish"] == "stained" && s["material"] == "steel",
                "A stained finish is only available on fiberglass.",
                "finish",
                "material")),
        new ExcludesRule(
            "EX-FIRE-SIDELITES",
            "A 20-minute fire rating excludes sidelites.",
            new RuleClause(
                s => s["fireRating"] == "20min" && s["sidelites"] != "none",
                "Fire-rated units ship as a single door. Remove the sidelites.",
                "fireRating",
                "sidelites")),
        new ExcludesRule(
            "EX-FIRE-TRANSOM",
            "A 20-minute fire rating excludes a transom.",
            new RuleClause(
                s => s["fireRating"] == "20min" && s["transom"] == "yes",
                "Fire-rated units cannot take a transom.",
                "fireRating",
                "transom")),
        new ExcludesRule(
            "EX-DECOR-30",
            "Decorative glass excludes a 30-inch slab.",
            new RuleClause(
                s => s["glass"] == "decorative" && s["slabWidth"] == "30",
                "Decorative glass needs a 32-inch or wider slab.",
                "glass",
                "slabWidth")),
        new RequiresRule(
            "RQ-FIRE-STEEL",
            "A 20-minute fire rating requires a steel slab.",
            new RuleClause(
                s => s["fireRating"] == "20min" && s["material"] != "steel",
                "A 20-minute fire rating requires a steel slab.",
                "fireRating",
                "material")),
        new RequiresRule(
            "RQ-FIRE-SPRING",
            "A 20-minute fire rating requires spring hinges.",
            new RuleClause(
                s => s["fireRating"] == "20min" && s["hingeType"] != "spring",
                "A 20-minute fire rating requires spring hinges.",
                "fireRating",
                "hingeType")),
        new RequiresRule(
            "RQ-TRANSOM-80",
            "A transom requires the 80-inch height.",
            new RuleClause(
                s => s["transom"] == "yes" && s["height"] != "80",
                "A transom fits the 80-inch height only.",
                "transom",
                "height")),
        new RequiresRule(
            "RQ-SIDELITE-WIDTH",
            "Sidelites require a sidelite width, and a sidelite width requires sidelites.",
            new RuleClause(
                s => s["sidelites"] != "none" && s["sideliteWidth"] == "none",
                "Choose a sidelite width.",
                "sidelites",
                "sideliteWidth"),
            new RuleClause(
                s => s["sidelites"] == "none" && s["sideliteWidth"] != "none",
                "Sidelite width applies only when sidelites are selected.",
                "sidelites",
                "sideliteWidth")),
        new RequiresRule(
            "RQ-SPRING-STEEL",
            "Spring hinges require a steel slab.",
            new RuleClause(
                s => s["hingeType"] == "spring" && s["material"] != "steel",
                "Spring hinges are fitted to steel slabs only.",
                "hingeType",
                "material")),
        new DerivedRule(
            "DV-UNIT-WIDTH",
            "Unit width: slab plus sidelites and mullions plus the jamb allowance.",
            (s, derived) => derived["unitWidthIn"] = Inches(UnitWidth(s))),
        new DerivedRule(
            "DV-UNIT-HEIGHT",
            "Unit height: slab height plus threshold, head jamb and any transom.",
            (s, derived) => derived["unitHeightIn"] = Inches(UnitHeight(s))),
        new DerivedRule(
            "DV-ROUGH-OPENING",
            "Rough opening: unit size plus the margin.",
            (s, derived) =>
            {
                derived["roughOpeningWidthIn"] = Inches(UnitWidth(s) + RoughOpeningMarginIn);
                derived["roughOpeningHeightIn"] = Inches(UnitHeight(s) + RoughOpeningMarginIn);
            }),
        new AdderRule(
            "AD-MATERIAL",
            "Fiberglass slab adder.",
            s => s["material"] == "fiberglass" ? new AdderOutcome("Fiberglass slab", 180.00m) : null),
        new AdderRule(
            "AD-WIDTH",
            "34-inch slab adder; the 30, 32 and default 36-inch slabs are included.",
            s => s["slabWidth"] == "34" ? new AdderOutcome("34-inch slab", 15.00m) : null),
        new AdderRule(
            "AD-HEIGHT",
            "96-inch height adder with two extra days.",
            s => s["height"] == "96" ? new AdderOutcome("96-inch height", 90.00m, 2) : null),
        new AdderRule(
            "AD-GLASS",
            "Glass adder by style; decorative adds three days.",
            s => s["glass"] switch
            {
                "halfLite" => new AdderOutcome("Half-lite glass", 95.00m),
                "fullLite" => new AdderOutcome("Full-lite glass", 140.00m),
                "decorative" => new AdderOutcome("Decorative glass", 260.00m, 3),
                _ => null,
            }),
        new AdderRule(
            "AD-SIDELITES",
            "Sidelite adder per panel, plus more for the 14-inch panel.",
            s =>
            {
                int count = s.SideliteCount;
                if (count == 0)
                {
                    return null;
                }

                decimal perPanel = 210.00m + (s["sideliteWidth"] == "14" ? 20.00m : 0m);
                string width = s["sideliteWidth"];
                string label = width == "none" ? $"{count} x sidelite" : $"{count} x {width}-inch sidelite";
                return new AdderOutcome(label, count * perPanel);
            }),
        new AdderRule(
            "AD-TRANSOM",
            "Transom adder with two extra days.",
            s => s["transom"] == "yes" ? new AdderOutcome("Transom", 190.00m, 2) : null),
        new AdderRule(
            "AD-JAMB",
            "6-9/16 inch jamb adder.",
            s => s["jambDepth"] == "6.5625" ? new AdderOutcome("6-9/16 inch jamb", 45.00m) : null),
        new AdderRule(
            "AD-BORE",
            "Double bore adder.",
            s => s["bore"] == "double" ? new AdderOutcome("Double bore", 35.00m) : null),
        new AdderRule(
            "AD-HINGE",
            "Spring hinge adder.",
            s => s["hingeType"] == "spring" ? new AdderOutcome("Spring hinges", 60.00m) : null),
        new AdderRule(
            "AD-FINISH",
            "Painted adds three days; stained adds five.",
            s => s["finish"] switch
            {
                "painted" => new AdderOutcome("Painted finish", 120.00m, 3),
                "stained" => new AdderOutcome("Stained finish", 160.00m, 5),
                _ => null,
            }),
        new AdderRule(
            "AD-BRICKMOLD",
            "Brick mold is included; selecting none removes nothing and adds nothing.",
            _ => null),
        new AdderRule(
            "AD-FIRE",
            "20-minute fire rating adder with seven extra days.",
            s => s["fireRating"] == "20min" ? new AdderOutcome("20-minute fire rating", 150.00m, 7) : null),
    ];

    /// <summary>Formats inches with up to four decimals and no trailing zeros.</summary>
    public static string Inches(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    private static decimal UnitWidth(Selection s) =>
        s.Number("slabWidth") + (s.SideliteCount * (s.Number("sideliteWidth") + MullionIn)) + JambAllowanceIn;

    private static decimal UnitHeight(Selection s) =>
        s.Number("height") + ThresholdIn + HeadJambIn + (s["transom"] == "yes" ? TransomHeightIn : 0m);
}
