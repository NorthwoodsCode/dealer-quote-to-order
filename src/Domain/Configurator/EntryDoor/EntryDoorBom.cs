namespace DealerQuoteToOrder.Domain.Configurator;

/// <summary>Builds the bill of materials of an entry door configuration.</summary>
internal static class EntryDoorBom
{
    private static readonly string[] Widths = ["30", "32", "34", "36"];
    private static readonly string[] Heights = ["80", "96"];

    private static readonly IReadOnlyDictionary<string, string> Descriptions = BuildDescriptions();

    public static IReadOnlyList<string> Catalog { get; } = [.. Descriptions.Keys];

    public static string SlabSku(Selection s) =>
        $"SLAB-{(s["material"] == "steel" ? "ST" : "FG")}-{s["slabWidth"]}-{s["height"]}";

    public static IReadOnlyList<BomLine> Build(Selection s)
    {
        List<BomLine> lines = [Line(SlabSku(s), 1), Line(s["jambDepth"] == "4.5625" ? "FRAME-4916" : "FRAME-6916", 1)];
        lines.Add(Line(s["hingeType"] == "spring" ? "HINGE-SPR-3" : "HINGE-STD-3", 1));
        lines.Add(Line(s["bore"] == "double" ? "BORE-DBL" : "BORE-SGL", 1));

        string? glass = s["glass"] switch
        {
            "halfLite" => "GLS-HALF",
            "fullLite" => "GLS-FULL",
            "decorative" => "GLS-DECOR",
            _ => null,
        };
        AddIf(lines, glass is not null, glass ?? string.Empty, 1);
        AddIf(lines, s.SideliteCount > 0, s["sideliteWidth"] == "14" ? "SIDELITE-14" : "SIDELITE-12", s.SideliteCount);
        AddIf(lines, s["transom"] == "yes", "TRANSOM-14", 1);
        AddIf(lines, s["brickMold"] == "yes", "BRICKMOLD-SET", 1);
        AddIf(lines, s["finish"] != "primed", s["finish"] == "painted" ? "FINISH-PAINT" : "FINISH-STAIN", 1);
        AddIf(lines, s["fireRating"] == "20min", "FIRE-20-KIT", 1);
        lines.Add(Line("WSTRIP-SET", 1));
        lines.Add(Line("SILL-ADJ", 1));
        return lines;
    }

    private static void AddIf(List<BomLine> lines, bool condition, string sku, int qty)
    {
        if (condition)
        {
            lines.Add(Line(sku, qty));
        }
    }

    private static BomLine Line(string sku, int qty) => new(sku, Descriptions[sku], qty);

    private static Dictionary<string, string> BuildDescriptions()
    {
        Dictionary<string, string> descriptions = [];
        foreach ((string code, string name) in new[] { ("ST", "Steel"), ("FG", "Fiberglass") })
        {
            foreach (string width in Widths)
            {
                foreach (string height in Heights)
                {
                    descriptions[$"SLAB-{code}-{width}-{height}"] = $"{name} door slab {width} x {height}";
                }
            }
        }

        descriptions["FRAME-4916"] = "Frame kit, 4-9/16 inch jamb";
        descriptions["FRAME-6916"] = "Frame kit, 6-9/16 inch jamb";
        descriptions["HINGE-STD-3"] = "Standard hinge kit";
        descriptions["HINGE-SPR-3"] = "Spring hinge kit";
        descriptions["BORE-SGL"] = "Single bore prep";
        descriptions["BORE-DBL"] = "Double bore prep";
        descriptions["GLS-HALF"] = "Half-lite glass insert";
        descriptions["GLS-FULL"] = "Full-lite glass insert";
        descriptions["GLS-DECOR"] = "Decorative glass insert";
        descriptions["SIDELITE-12"] = "Sidelite panel, 12 inch";
        descriptions["SIDELITE-14"] = "Sidelite panel, 14 inch";
        descriptions["TRANSOM-14"] = "Transom, 14 inch";
        descriptions["BRICKMOLD-SET"] = "Brick mold set";
        descriptions["FINISH-PAINT"] = "Paint finish kit";
        descriptions["FINISH-STAIN"] = "Stain finish kit";
        descriptions["FIRE-20-KIT"] = "Fire label kit, 20 minute";
        descriptions["WSTRIP-SET"] = "Weatherstrip set";
        descriptions["SILL-ADJ"] = "Adjustable sill";
        return descriptions;
    }
}
