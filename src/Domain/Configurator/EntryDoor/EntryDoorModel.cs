namespace DealerQuoteToOrder.Domain.Configurator;

/// <summary>The Entry Door System: a slab, frame, glass, sidelites and finish configured against fire, size and finish rules.</summary>
public sealed class EntryDoorModel : IConfigurableModel
{
    private const int BaseLeadTimeDays = 10;

    private static readonly ConfiguratorSchema SchemaValue = new(
        "entry-door",
        "Entry Door System",
        "ENTRY-DOOR-SYS",
        EntryDoorOptions.All,
        [.. EntryDoorRules.All.Select(rule => rule.Definition)],
        new Dictionary<string, decimal>
        {
            ["jambAllowanceIn"] = EntryDoorRules.JambAllowanceIn,
            ["mullionIn"] = EntryDoorRules.MullionIn,
            ["thresholdIn"] = EntryDoorRules.ThresholdIn,
            ["headJambIn"] = EntryDoorRules.HeadJambIn,
            ["transomHeightIn"] = EntryDoorRules.TransomHeightIn,
            ["roughOpeningMarginIn"] = EntryDoorRules.RoughOpeningMarginIn,
        });

    /// <summary>Gets every SKU the bill of materials can emit, for seed validation.</summary>
    public static IReadOnlyList<string> BomCatalog => EntryDoorBom.Catalog;

    /// <inheritdoc />
    public string Model => SchemaValue.Model;

    /// <inheritdoc />
    public ConfiguratorSchema Schema => SchemaValue;

    /// <inheritdoc />
    public ConfigurationResult Validate(IReadOnlyDictionary<string, string> selections)
    {
        ArgumentNullException.ThrowIfNull(selections);

        EvaluationState state = new();
        Selection selection = Resolve(selections, state);

        foreach (IRule rule in EntryDoorRules.All)
        {
            rule.Evaluate(selection, state);
        }

        state.Derived["slabSku"] = EntryDoorBom.SlabSku(selection);
        state.Derived["unitLabel"] =
            $"{selection["slabWidth"]} x {selection["height"]} {selection["material"]}, {selection["handing"]}-hand {selection["swing"]}";

        return new ConfigurationResult(
            Model,
            state.Violations.Count == 0,
            state.Violations,
            state.Derived,
            EntryDoorBom.Build(selection),
            state.Adders,
            BaseLeadTimeDays + state.AdderLeadTimeDays);
    }

    private static Selection Resolve(IReadOnlyDictionary<string, string> selections, EvaluationState state)
    {
        foreach (string optionId in selections.Keys.Where(key => SchemaValue.Options.All(option => option.Id != key)))
        {
            state.Violations.Add(new Violation("OPTION", $"'{optionId}' is not an option of the entry door.", [optionId]));
        }

        Dictionary<string, string> resolved = [];
        foreach (OptionDefinition option in SchemaValue.Options)
        {
            if (selections.TryGetValue(option.Id, out string? value) && option.Values.Any(candidate => candidate.Value == value))
            {
                resolved[option.Id] = value;
                continue;
            }

            if (value is not null)
            {
                state.Violations.Add(new Violation("OPTION", $"'{value}' is not a value of the {option.Id} option.", [option.Id]));
            }

            resolved[option.Id] = option.DefaultValue;
        }

        return new Selection(resolved);
    }
}
