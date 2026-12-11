using System.Text.Json.Serialization;

namespace DealerQuoteToOrder.Domain.Pricing;

/// <summary>A customer's price for one product, per base unit.</summary>
/// <param name="CustomerId">Customer code.</param>
/// <param name="ProductId">Product item number.</param>
/// <param name="ListPrice">List price per base unit.</param>
/// <param name="ContractUnitPrice">Contract price per base unit (serialized as <c>contractPrice</c>; a member cannot share its type's name).</param>
/// <param name="Breaks">Quantity breaks in base units, ascending by minimum quantity.</param>
public sealed record ContractPrice(
    string CustomerId,
    string ProductId,
    decimal ListPrice,
    [property: JsonPropertyName("contractPrice")] decimal ContractUnitPrice,
    IReadOnlyList<PriceBreak> Breaks);
