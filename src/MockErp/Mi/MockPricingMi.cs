using System.Globalization;
using DealerQuoteToOrder.Domain.Catalog;
using DealerQuoteToOrder.Domain.Pricing;

namespace DealerQuoteToOrder.MockErp.Mi;

/// <summary>Program <c>MockPricingMI</c>: contract prices and quantity breaks computed from the seed.</summary>
public sealed class MockPricingMi(MockCatalog catalog) : IMiProgram
{
    private const int MaxQuantity = 9999;

    /// <inheritdoc />
    public string Name => "MockPricingMI";

    /// <inheritdoc />
    public MiTransaction? Find(string transaction) => transaction switch
    {
        "MockGetPrice" => GetPrice,
        "MockLstPriceBreak" => ListPriceBreaks,
        _ => null,
    };

    private static string Money(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    private MiResult? Resolve(MiInput input, out Product product, out ContractPrice price, out string uom)
    {
        product = null!;
        price = null!;
        uom = string.Empty;
        string? cuno = input.Get("CUNO");
        if (cuno is null)
        {
            return MiResult.Fail("MISSING_FIELD", "Field CUNO is mandatory.", "CUNO");
        }

        string? itno = input.Get("ITNO");
        if (itno is null)
        {
            return MiResult.Fail("MISSING_FIELD", "Field ITNO is mandatory.", "ITNO");
        }

        if (!catalog.Customers.Contains(cuno))
        {
            return MiResult.Fail("UNKNOWN_CUSTOMER", $"Customer {cuno} does not exist.", "CUNO");
        }

        Product? found = catalog.FindProduct(itno);
        ContractPrice? contract = catalog.FindPrice(cuno, itno);
        if (found is null || contract is null)
        {
            return MiResult.Fail("UNKNOWN_ITEM", $"Item {itno} does not exist.", "ITNO");
        }

        string requested = input.Get("ALUN") ?? found.BaseUom;
        if (!found.Sells(requested))
        {
            return MiResult.Fail("UNKNOWN_ITEM", $"Item {itno} is not sold in unit {requested}.", "ALUN");
        }

        product = found;
        price = contract;
        uom = requested;
        return null;
    }

    private MiResult GetPrice(MiInput input)
    {
        MiResult? failure = Resolve(input, out Product product, out ContractPrice price, out string uom);
        if (failure is not null)
        {
            return failure;
        }

        string orqt = input.Get("ORQT") ?? "1";
        if (!int.TryParse(orqt, NumberStyles.None, CultureInfo.InvariantCulture, out int qty) || qty < 1 || qty > MaxQuantity)
        {
            return MiResult.Fail("MISSING_FIELD", $"Field ORQT must be a whole number from 1 to {MaxQuantity}.", "ORQT");
        }

        PriceQuote quote = PriceCalculator.Quote(product, price, uom, qty);
        return MiResult.Ok(new Dictionary<string, string>
        {
            ["ITNO"] = product.Id,
            ["ALUN"] = uom,
            ["ORQT"] = qty.ToString(CultureInfo.InvariantCulture),
            ["SAPR"] = Money(quote.UnitPrice),
            ["LNAM"] = Money(quote.ExtendedPrice),
            ["CUCD"] = quote.Currency,
            ["MockListPrice"] = Money(quote.ListPrice),
        });
    }

    private MiResult ListPriceBreaks(MiInput input)
    {
        MiResult? failure = Resolve(input, out Product product, out ContractPrice price, out string uom);
        if (failure is not null)
        {
            return failure;
        }

        int factor = product.Unit(uom).Factor;
        return MiResult.Ok(price.Breaks.OrderBy(priceBreak => priceBreak.MinQty).Select(priceBreak =>
            (IReadOnlyDictionary<string, string>)new Dictionary<string, string>
            {
                ["ITNO"] = product.Id,
                ["ALUN"] = uom,
                ["ORQT"] = ((priceBreak.MinQty + factor - 1) / factor).ToString(CultureInfo.InvariantCulture),
                ["SAPR"] = Money(Math.Round(priceBreak.UnitPrice * factor, 2, MidpointRounding.ToEven)),
            }));
    }
}
