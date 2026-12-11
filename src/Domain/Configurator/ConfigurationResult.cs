namespace DealerQuoteToOrder.Domain.Configurator;

/// <summary>A broken rule.</summary>
/// <param name="RuleId">The rule id, or <c>OPTION</c> for an unknown option or value.</param>
/// <param name="Message">Plain-language explanation for the buyer.</param>
/// <param name="OptionIds">The options involved, so a client can mark them.</param>
public sealed record Violation(string RuleId, string Message, IReadOnlyList<string> OptionIds);

/// <summary>One line of the bill of materials.</summary>
/// <param name="Sku">Catalog item number.</param>
/// <param name="Description">What the part is.</param>
/// <param name="Qty">Quantity per configured unit.</param>
public sealed record BomLine(string Sku, string Description, int Qty);

/// <summary>A price addition triggered by a selection.</summary>
/// <param name="RuleId">The adder rule id.</param>
/// <param name="Label">What is being charged for.</param>
/// <param name="Amount">Amount in US dollars on top of the ERP-priced base.</param>
public sealed record PriceAdder(string RuleId, string Label, decimal Amount);

/// <summary>The outcome of validating one configuration.</summary>
/// <param name="Model">Model id.</param>
/// <param name="Valid">True when there are no violations.</param>
/// <param name="Violations">Broken rules, in rule order.</param>
/// <param name="Derived">Derived values; computed even when invalid.</param>
/// <param name="Bom">Bill of materials; computed even when invalid.</param>
/// <param name="Adders">Price adders; computed even when invalid.</param>
/// <param name="LeadTimeDays">Base lead time plus the days adders add.</param>
public sealed record ConfigurationResult(
    string Model,
    bool Valid,
    IReadOnlyList<Violation> Violations,
    IReadOnlyDictionary<string, string> Derived,
    IReadOnlyList<BomLine> Bom,
    IReadOnlyList<PriceAdder> Adders,
    int LeadTimeDays);
