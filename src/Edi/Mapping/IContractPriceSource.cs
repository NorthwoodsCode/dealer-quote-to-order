namespace DealerQuoteToOrder.Edi.Mapping;

/// <summary>Where the mapper gets contract prices. The Api and the browser preview both back it with the seeded price book.</summary>
public interface IContractPriceSource
{
    /// <summary>Quotes a product in a unit at a quantity for the partner's customer.</summary>
    /// <param name="productId">Our catalog item number.</param>
    /// <param name="uom">The unit asked for; it need not be one the product sells (the mapper decides what that means).</param>
    /// <param name="qty">Quantity in that unit.</param>
    /// <returns>The quote, or null when the product is unknown or has no price.</returns>
    public ContractQuote? Quote(string productId, string uom, int qty);
}
