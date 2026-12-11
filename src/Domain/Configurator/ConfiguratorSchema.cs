namespace DealerQuoteToOrder.Domain.Configurator;

/// <summary>One selectable value of an option.</summary>
/// <param name="Value">Stable value sent by clients, for example <c>fiberglass</c>.</param>
/// <param name="Label">Display label.</param>
public sealed record OptionValue(string Value, string Label);

/// <summary>One option a buyer chooses while configuring a product.</summary>
/// <param name="Id">Stable option id, for example <c>slabWidth</c>.</param>
/// <param name="Label">Display label.</param>
/// <param name="Values">Allowed values; the default is listed first.</param>
/// <param name="DefaultValue">Value used when the option is not selected.</param>
public sealed record OptionDefinition(string Id, string Label, IReadOnlyList<OptionValue> Values, string DefaultValue);

/// <summary>What a rule does.</summary>
public enum RuleKind
{
    /// <summary>Forbids a combination of selections.</summary>
    Excludes,

    /// <summary>Demands a companion selection.</summary>
    Requires,

    /// <summary>Computes a value from the selections.</summary>
    Derived,

    /// <summary>Adds to the price and the lead time.</summary>
    Adder,
}

/// <summary>A rule as published in the schema.</summary>
/// <param name="Id">Stable rule id, for example <c>EX-FIRE-GLASS</c>.</param>
/// <param name="Kind">What the rule does.</param>
/// <param name="Description">Plain-language description.</param>
public sealed record RuleDefinition(string Id, RuleKind Kind, string Description);

/// <summary>Everything a client needs to render a configurator for one model.</summary>
/// <param name="Model">Model id, for example <c>entry-door</c>.</param>
/// <param name="Name">Display name.</param>
/// <param name="BaseProductId">Catalog product whose ERP price is the base of every configured unit.</param>
/// <param name="Options">The options in display order.</param>
/// <param name="Rules">Every rule the model applies.</param>
/// <param name="Constants">Named constants the derived rules use, in inches.</param>
public sealed record ConfiguratorSchema(
    string Model,
    string Name,
    string BaseProductId,
    IReadOnlyList<OptionDefinition> Options,
    IReadOnlyList<RuleDefinition> Rules,
    IReadOnlyDictionary<string, decimal> Constants);
