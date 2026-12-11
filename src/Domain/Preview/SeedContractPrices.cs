using DealerQuoteToOrder.Domain.Catalog;
using DealerQuoteToOrder.Domain.Pricing;
using DealerQuoteToOrder.Domain.Seed;
using DealerQuoteToOrder.Edi.Mapping;

namespace DealerQuoteToOrder.Domain.Preview;

/// <summary>
/// Contract prices from the seeded price book for one customer, in the shape the EDI mapper asks for. The Api and the browser preview
/// both use it, so a partner's variance check and the playground agree with the prices the ERP mock gives. A unit the product does not
/// sell is quoted at the base unit's price: the mapper reads the quote's unit list and decides what that means.
/// </summary>
public sealed class SeedContractPrices : IContractPriceSource
{
    private readonly Dictionary<string, Product> products;
    private readonly Dictionary<string, ContractPrice> prices;

    /// <summary>Creates the source.</summary>
    /// <param name="seed">The seed snapshot.</param>
    /// <param name="customerId">The customer whose contract prices apply.</param>
    public SeedContractPrices(SeedSnapshot seed, string customerId)
    {
        ArgumentNullException.ThrowIfNull(seed);
        ArgumentException.ThrowIfNullOrEmpty(customerId);
        products = seed.Products.ToDictionary(product => product.Id, StringComparer.Ordinal);
        prices = seed.Prices.Where(price => price.CustomerId == customerId).ToDictionary(price => price.ProductId, StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public ContractQuote? Quote(string productId, string uom, int qty)
    {
        if (qty < 1 || !products.TryGetValue(productId, out Product? product) || !prices.TryGetValue(productId, out ContractPrice? price))
        {
            return null;
        }

        string quoteUnit = product.Sells(uom) ? uom : product.BaseUom;
        PriceQuote quote = PriceCalculator.Quote(product, price, quoteUnit, qty);
        return new ContractQuote(
            product.Id,
            product.Name,
            quoteUnit,
            quote.UnitPrice,
            [.. product.Units.Select(unit => new UnitOption(unit.Uom, unit.Factor))]);
    }
}
