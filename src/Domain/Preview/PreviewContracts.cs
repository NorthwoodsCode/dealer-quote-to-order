using System.Text.Json.Serialization;

namespace DealerQuoteToOrder.Domain.Preview;

/// <summary>Input of <see cref="PreviewFunctions.ValidateConfiguration"/>.</summary>
/// <param name="Model">Configurator model id, for example <c>entry-door</c>.</param>
/// <param name="Selections">Option id to chosen value.</param>
/// <param name="Qty">Quantity of configured units, 1 to 9999; one when absent.</param>
/// <param name="CustomerId">Customer whose contract price applies; absent for an anonymous visitor.</param>
/// <param name="AsOf">The moment stamped on the price; the current time when absent.</param>
public sealed record PreviewValidateRequest(
    string? Model,
    Dictionary<string, string>? Selections,
    int? Qty,
    string? CustomerId,
    DateTimeOffset? AsOf);

/// <summary>One line of a <see cref="PreviewPriceRequest"/>.</summary>
/// <param name="ProductId">Product item number.</param>
/// <param name="Uom">Unit code.</param>
/// <param name="Qty">Quantity in that unit, 1 to 9999.</param>
public sealed record PreviewPriceLine(string? ProductId, string? Uom, int Qty);

/// <summary>Input of <see cref="PreviewFunctions.PriceLines"/>.</summary>
/// <param name="CustomerId">Customer whose contract prices apply.</param>
/// <param name="AsOf">The moment stamped on each price; the current time when absent.</param>
/// <param name="Lines">One to fifty lines.</param>
public sealed record PreviewPriceRequest(string? CustomerId, DateTimeOffset? AsOf, List<PreviewPriceLine>? Lines);

/// <summary><c>Violation</c> in the storefront contract.</summary>
/// <param name="RuleId">Rule id, or <c>OPTION</c> for an unknown option or value.</param>
/// <param name="Message">Plain-language reason.</param>
/// <param name="OptionIds">Options involved.</param>
public sealed record PreviewViolation(string RuleId, string Message, IReadOnlyList<string> OptionIds);

/// <summary><c>BomLine</c> in the storefront contract.</summary>
/// <param name="Sku">Catalog item number.</param>
/// <param name="Description">What the part is.</param>
/// <param name="Qty">Quantity per configured unit.</param>
public sealed record PreviewBomLine(string Sku, string Description, int Qty);

/// <summary><c>PriceAdder</c> in the storefront contract.</summary>
/// <param name="RuleId">Rule that added the amount.</param>
/// <param name="Label">Display label.</param>
/// <param name="Amount">Amount in dollars.</param>
public sealed record PreviewPriceAdder(string RuleId, string Label, decimal Amount);

/// <summary><c>ConfiguredPrice</c> in the storefront contract.</summary>
/// <param name="Base">List price of the base model.</param>
/// <param name="Adders">Price adders from the selections.</param>
/// <param name="ContractAdjustment">Contract price minus list price.</param>
/// <param name="Total">Contract price plus all adders.</param>
/// <param name="Currency">ISO currency code.</param>
/// <param name="Source">Where the price came from; <see cref="PreviewFunctions.PriceSource"/>.</param>
/// <param name="AsOf">When the price was given.</param>
public sealed record PreviewConfiguredPrice(
    decimal Base,
    IReadOnlyList<PreviewPriceAdder> Adders,
    decimal ContractAdjustment,
    decimal Total,
    string Currency,
    string Source,
    DateTimeOffset AsOf);

/// <summary><c>ConfigurationResult</c> in the storefront contract.</summary>
/// <param name="Model">Model id.</param>
/// <param name="Valid">True when there are no violations.</param>
/// <param name="Violations">Broken rules.</param>
/// <param name="Derived">Derived values by name.</param>
/// <param name="Bom">Bill of materials.</param>
/// <param name="Price">The configured price; absent without a customer or a base contract price.</param>
/// <param name="LeadTimeDays">Lead time in days.</param>
public sealed record PreviewConfigurationResult(
    string Model,
    bool Valid,
    IReadOnlyList<PreviewViolation> Violations,
    IReadOnlyDictionary<string, string> Derived,
    IReadOnlyList<PreviewBomLine> Bom,
    PreviewConfiguredPrice? Price,
    int LeadTimeDays);

/// <summary><c>PriceBreak</c> in the storefront contract.</summary>
/// <param name="MinQty">Smallest quantity, in the requested unit, at which the break applies.</param>
/// <param name="UnitPrice">Unit price at that quantity.</param>
public sealed record PreviewPriceBreak(int MinQty, decimal UnitPrice);

/// <summary><c>PriceResult</c> in the storefront contract.</summary>
/// <param name="ProductId">Product item number.</param>
/// <param name="Uom">Unit code.</param>
/// <param name="Qty">Quantity priced.</param>
/// <param name="UnitPrice">Contract unit price at this quantity.</param>
/// <param name="ExtendedPrice">Line amount.</param>
/// <param name="ListPrice">List price per unit.</param>
/// <param name="Currency">ISO currency code.</param>
/// <param name="Source">Where the price came from; <see cref="PreviewFunctions.PriceSource"/>.</param>
/// <param name="AsOf">When the price was given.</param>
/// <param name="Breaks">Quantity breaks, ascending.</param>
public sealed record PreviewPriceResult(
    string ProductId,
    string Uom,
    int Qty,
    decimal UnitPrice,
    decimal ExtendedPrice,
    decimal ListPrice,
    string Currency,
    string Source,
    DateTimeOffset AsOf,
    IReadOnlyList<PreviewPriceBreak> Breaks);

/// <summary><c>PricingResponse</c> in the storefront contract.</summary>
/// <param name="Results">One result per requested line, in order.</param>
public sealed record PreviewPricingResponse(IReadOnlyList<PreviewPriceResult> Results);

/// <summary>The detail of a failed preview call.</summary>
/// <param name="Status">400 for a bad request, 404 for an unknown model.</param>
/// <param name="Field">The request field at fault, for example <c>lines[0].uom</c>.</param>
/// <param name="Message">Plain-language reason.</param>
public sealed record PreviewErrorBody(int Status, string Field, string Message);

/// <summary>The JSON a failed preview call returns: <c>{ "error": { ... } }</c>.</summary>
/// <param name="Error">The failure.</param>
public sealed record PreviewError(PreviewErrorBody Error);

/// <summary>Source-generated JSON metadata for every preview type; keeps the browser build free of reflection serialization.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(PreviewValidateRequest))]
[JsonSerializable(typeof(PreviewPriceRequest))]
[JsonSerializable(typeof(PreviewConfigurationResult))]
[JsonSerializable(typeof(PreviewPricingResponse))]
[JsonSerializable(typeof(PreviewError))]
public sealed partial class PreviewJsonContext : JsonSerializerContext;
