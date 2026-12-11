namespace DealerQuoteToOrder.Domain.Pricing;

/// <summary>The price of a quantity of one product in one unit for one customer.</summary>
/// <param name="ProductId">Product item number.</param>
/// <param name="Uom">Unit the quote is expressed in.</param>
/// <param name="Qty">Quantity in that unit.</param>
/// <param name="UnitPrice">Price per requested unit after contract price and quantity breaks.</param>
/// <param name="ExtendedPrice">Unit price times quantity.</param>
/// <param name="ListPrice">List price per requested unit.</param>
/// <param name="Currency">ISO currency code.</param>
/// <param name="Breaks">The customer's quantity breaks in base units, for display.</param>
public sealed record PriceQuote(
    string ProductId,
    string Uom,
    int Qty,
    decimal UnitPrice,
    decimal ExtendedPrice,
    decimal ListPrice,
    string Currency,
    IReadOnlyList<PriceBreak> Breaks);
