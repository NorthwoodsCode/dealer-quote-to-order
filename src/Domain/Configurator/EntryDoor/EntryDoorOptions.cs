namespace DealerQuoteToOrder.Domain.Configurator;

/// <summary>The fifteen options of the entry door, default value first.</summary>
internal static class EntryDoorOptions
{
    public static IReadOnlyList<OptionDefinition> All { get; } =
    [
        Option("material", "Material", ("steel", "Steel"), ("fiberglass", "Fiberglass")),
        Option("slabWidth", "Slab width", ("36", "36 in"), ("30", "30 in"), ("32", "32 in"), ("34", "34 in")),
        Option("height", "Height", ("80", "80 in"), ("96", "96 in")),
        Option("handing", "Handing", ("right", "Right-hand"), ("left", "Left-hand")),
        Option("swing", "Swing", ("inswing", "Inswing"), ("outswing", "Outswing")),
        Option("glass", "Glass", ("none", "None"), ("halfLite", "Half-lite"), ("fullLite", "Full-lite"), ("decorative", "Decorative")),
        Option("sidelites", "Sidelites", ("none", "None"), ("left", "Left"), ("right", "Right"), ("both", "Both")),
        Option("sideliteWidth", "Sidelite width", ("none", "None"), ("12", "12 in"), ("14", "14 in")),
        Option("transom", "Transom", ("no", "No"), ("yes", "Yes")),
        Option("jambDepth", "Jamb depth", ("4.5625", "4-9/16\""), ("6.5625", "6-9/16\"")),
        Option("bore", "Bore", ("single", "Single"), ("double", "Double")),
        Option("hingeType", "Hinges", ("standard", "Standard"), ("spring", "Spring")),
        Option("finish", "Finish", ("primed", "Primed"), ("painted", "Painted"), ("stained", "Stained")),
        Option("brickMold", "Brick mold", ("yes", "Yes"), ("no", "No")),
        Option("fireRating", "Fire rating", ("none", "None"), ("20min", "20 minute")),
    ];

    private static OptionDefinition Option(string id, string label, params (string Value, string Label)[] values) =>
        new(id, label, [.. values.Select(pair => new OptionValue(pair.Value, pair.Label))], values[0].Value);
}
