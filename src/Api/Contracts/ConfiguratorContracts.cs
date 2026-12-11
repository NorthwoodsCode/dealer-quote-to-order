using DealerQuoteToOrder.Domain.Configurator;

namespace DealerQuoteToOrder.Api.Contracts;

/// <summary><c>OptionValue</c> in the storefront contract.</summary>
/// <param name="Value">The stored value.</param>
/// <param name="Label">Display label.</param>
public sealed record OptionValueResponse(string Value, string Label);

/// <summary><c>OptionDefinition</c> in the storefront contract.</summary>
/// <param name="Id">Option id.</param>
/// <param name="Label">Display label.</param>
/// <param name="Values">Allowed values.</param>
/// <param name="DefaultValue">Value selected by default.</param>
public sealed record OptionDefinitionResponse(string Id, string Label, IReadOnlyList<OptionValueResponse> Values, string DefaultValue);

/// <summary><c>RuleDefinition</c> in the storefront contract.</summary>
/// <param name="Id">Rule id.</param>
/// <param name="Kind">Rule kind in camel case.</param>
/// <param name="Description">Plain-language description.</param>
public sealed record RuleDefinitionResponse(string Id, string Kind, string Description);

/// <summary><c>ConfiguratorSchema</c> in the storefront contract.</summary>
/// <param name="Model">Model id.</param>
/// <param name="Name">Display name.</param>
/// <param name="BaseProductId">The catalog product the ERP prices.</param>
/// <param name="Options">The options.</param>
/// <param name="Rules">The rule list.</param>
/// <param name="Constants">Named constants of the derived rules.</param>
public sealed record ConfiguratorSchemaResponse(
    string Model,
    string Name,
    string BaseProductId,
    IReadOnlyList<OptionDefinitionResponse> Options,
    IReadOnlyList<RuleDefinitionResponse> Rules,
    IReadOnlyDictionary<string, decimal> Constants)
{
    /// <summary>Shapes a Domain schema for the wire.</summary>
    public static ConfiguratorSchemaResponse From(ConfiguratorSchema schema) => new(
        schema.Model,
        schema.Name,
        schema.BaseProductId,
        [.. schema.Options.Select(option => new OptionDefinitionResponse(
            option.Id,
            option.Label,
            [.. option.Values.Select(value => new OptionValueResponse(value.Value, value.Label))],
            option.DefaultValue))],
        [.. schema.Rules.Select(rule => new RuleDefinitionResponse(rule.Id, CamelCase(rule.Kind.ToString()), rule.Description))],
        schema.Constants);

    private static string CamelCase(string name) => char.ToLowerInvariant(name[0]) + name[1..];
}

/// <summary><c>ConfigurationRequest</c> in the storefront contract.</summary>
/// <param name="Selections">Option id to chosen value.</param>
/// <param name="Qty">Quantity for pricing; 1 when omitted.</param>
public sealed record ConfigurationRequest(Dictionary<string, string>? Selections, int? Qty);

/// <summary><c>Violation</c> in the storefront contract.</summary>
/// <param name="RuleId">Rule id.</param>
/// <param name="Message">Plain-language reason.</param>
/// <param name="OptionIds">The options involved.</param>
public sealed record ViolationResponse(string RuleId, string Message, IReadOnlyList<string> OptionIds);

/// <summary><c>BomLine</c> in the storefront contract.</summary>
/// <param name="Sku">Component SKU.</param>
/// <param name="Description">Component description.</param>
/// <param name="Qty">Quantity.</param>
public sealed record BomLineResponse(string Sku, string Description, int Qty);

/// <summary><c>PriceAdder</c> in the storefront contract.</summary>
/// <param name="RuleId">Rule that added the amount.</param>
/// <param name="Label">Display label.</param>
/// <param name="Amount">Amount in dollars.</param>
public sealed record PriceAdderResponse(string RuleId, string Label, decimal Amount);

/// <summary><c>ConfiguredPrice</c> in the storefront contract.</summary>
/// <param name="Base">ERP list price of the base model.</param>
/// <param name="Adders">Option adders.</param>
/// <param name="ContractAdjustment">Contract adjustment on the base; negative for a discount.</param>
/// <param name="Total">Contract base plus adders.</param>
/// <param name="Currency">ISO currency code.</param>
/// <param name="Source"><c>live</c> or <c>stale</c>.</param>
/// <param name="AsOf">When the ERP gave the base price.</param>
public sealed record ConfiguredPriceResponse(
    decimal Base,
    IReadOnlyList<PriceAdderResponse> Adders,
    decimal ContractAdjustment,
    decimal Total,
    string Currency,
    string Source,
    DateTimeOffset AsOf);

/// <summary><c>ConfigurationResult</c> in the storefront contract.</summary>
/// <param name="Model">Model id.</param>
/// <param name="Valid">True when no rule is violated.</param>
/// <param name="Violations">The violations.</param>
/// <param name="Derived">Derived values by name.</param>
/// <param name="Bom">Bill of materials.</param>
/// <param name="Price">The price block, present only for a signed-in buyer with a known base price.</param>
/// <param name="LeadTimeDays">Lead time in days.</param>
public sealed record ConfigurationResultResponse(
    string Model,
    bool Valid,
    IReadOnlyList<ViolationResponse> Violations,
    IReadOnlyDictionary<string, string> Derived,
    IReadOnlyList<BomLineResponse> Bom,
    ConfiguredPriceResponse? Price,
    int LeadTimeDays);
