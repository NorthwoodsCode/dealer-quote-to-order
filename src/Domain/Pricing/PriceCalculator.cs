using DealerQuoteToOrder.Domain.Catalog;

namespace DealerQuoteToOrder.Domain.Pricing;

/// <summary>Prices a quantity of a product for a customer from the contract price and quantity breaks.</summary>
public static class PriceCalculator
{
    private const string CurrencyCode = "USD";

    /// <summary>Quotes a quantity in a unit of measure.</summary>
    /// <param name="product">The product being priced.</param>
    /// <param name="price">The customer's price row for that product, per base unit.</param>
    /// <param name="uom">Requested unit code.</param>
    /// <param name="qty">Quantity in the requested unit.</param>
    /// <returns>The quote, rounded to two places (half to even).</returns>
    /// <exception cref="ArgumentException"><paramref name="qty"/> is below one or the product is not sold in <paramref name="uom"/>.</exception>
    public static PriceQuote Quote(Product product, ContractPrice price, string uom, int qty)
    {
        ArgumentNullException.ThrowIfNull(product);
        ArgumentNullException.ThrowIfNull(price);

        if (qty < 1)
        {
            throw new ArgumentException("Quantity must be at least 1.", nameof(qty));
        }

        if (!product.Sells(uom))
        {
            throw new ArgumentException($"Product '{product.Id}' is not sold in unit '{uom}'.", nameof(uom));
        }

        int factor = product.Unit(uom).Factor;
        int baseQty = qty * factor;
        PriceBreak? applicable = price.Breaks
            .Where(priceBreak => priceBreak.MinQty <= baseQty)
            .OrderByDescending(priceBreak => priceBreak.MinQty)
            .FirstOrDefault();

        decimal baseUnitPrice = applicable?.UnitPrice ?? price.ContractUnitPrice;
        decimal unitPrice = Round(baseUnitPrice * factor);

        return new PriceQuote(
            product.Id,
            uom,
            qty,
            unitPrice,
            Round(unitPrice * qty),
            Round(price.ListPrice * factor),
            CurrencyCode,
            price.Breaks);
    }

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.ToEven);
}
