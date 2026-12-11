using DealerQuoteToOrder.Domain.Configurator;

namespace DealerQuoteToOrder.Domain.Tests.Configurator;

internal static class EntryDoorTestSupport
{
    internal static readonly EntryDoorModel Model = new();

    internal static ConfigurationResult Validate(params (string Option, string Value)[] selections) =>
        Model.Validate(selections.ToDictionary(pair => pair.Option, pair => pair.Value));

    /// <summary>A valid 20-minute fire-rated steel door: the base for the fire rule cases.</summary>
    internal static (string, string)[] FireBase() =>
    [
        ("fireRating", "20min"),
        ("material", "steel"),
        ("hingeType", "spring"),
    ];

    internal static ConfigurationResult ValidateFire(params (string Option, string Value)[] changes) =>
        Validate([.. FireBase().Where(pair => changes.All(change => change.Option != pair.Item1)), .. changes]);

    internal static IReadOnlyList<string> RuleIds(ConfigurationResult result) =>
        result.Violations.Select(violation => violation.RuleId).ToList();

    internal static List<(string Sku, int Qty)> Bom(ConfigurationResult result) =>
        result.Bom.Select(line => (line.Sku, line.Qty)).ToList();
}
