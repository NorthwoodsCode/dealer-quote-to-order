using DealerQuoteToOrder.Edi.Mapping;

namespace DealerQuoteToOrder.Edi.Tests.Support;

/// <summary>A tiny price source for mapper tests that need exact numbers: one flat base price per product, a unit costs the base price times its factor.</summary>
internal sealed class FakePrices : IContractPriceSource
{
    private readonly Dictionary<string, (decimal Price, UnitOption[] Units)> products = [];

    public FakePrices Add(string productId, decimal basePrice, params UnitOption[] units)
    {
        products[productId] = (basePrice, units.Length == 0 ? [new UnitOption("EA", 1)] : units);
        return this;
    }

    public ContractQuote? Quote(string productId, string uom, int qty)
    {
        if (!products.TryGetValue(productId, out (decimal Price, UnitOption[] Units) product))
        {
            return null;
        }

        UnitOption unit = product.Units.FirstOrDefault(option => option.Uom == uom) ?? product.Units.First(option => option.Factor == 1);
        return new ContractQuote(productId, productId + " name", unit.Uom, product.Price * unit.Factor, product.Units);
    }
}
