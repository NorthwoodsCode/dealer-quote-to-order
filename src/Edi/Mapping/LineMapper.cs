using System.Globalization;
using DealerQuoteToOrder.Edi.Documents;
using DealerQuoteToOrder.Edi.Partners;

namespace DealerQuoteToOrder.Edi.Mapping;

/// <summary>Maps one PO line: cross-reference, unit, price check, the profile's within-tolerance price and its variance action.</summary>
internal sealed class LineMapper(PartnerProfile profile, ItemCrossReference items, IContractPriceSource prices)
{
    internal const string UnknownItem = "unknown item";
    internal const string PriceVariance = "price variance";
    internal const string QuantityTooLarge = "quantity too large";

    internal static string UnitNotSold(string uom) => $"unit of measure '{uom}' not sold";

    public (MappedLine Line, LineVariance? Variance) Map(PurchaseOrderLine850 line)
    {
        string buyerPart = line.ProductIds.GetValueOrDefault("BP") ?? string.Empty;
        int poQty = WholeQuantity(line.Qty);
        ItemCrossReferenceEntry? entry = buyerPart.Length == 0 ? null : items.Find(buyerPart);
        if (entry is null)
        {
            return (Rejected(line, buyerPart, null, null, poQty, UnknownItem), null);
        }

        if (line.Qty <= 0 || line.Qty != poQty)
        {
            return (Rejected(line, buyerPart, entry.ProductId, null, poQty, "quantity must be a whole number above zero"), null);
        }

        string poUnit = line.Uom.Trim();
        UnitMapping mapping = profile.UnitOfMeasureMap.GetValueOrDefault(poUnit) ?? new UnitMapping(poUnit, 1);
        if (poQty > int.MaxValue / mapping.Factor)
        {
            return (Rejected(line, buyerPart, entry.ProductId, null, poQty, QuantityTooLarge), null);
        }

        int qty = poQty * mapping.Factor;
        ContractQuote? quote = prices.Quote(entry.ProductId, mapping.Uom, qty);
        if (quote is null)
        {
            return (Rejected(line, buyerPart, null, null, poQty, UnknownItem), null);
        }

        if (!quote.Units.Any(option => option.Uom == mapping.Uom))
        {
            return (Rejected(line, buyerPart, quote.ProductId, quote.ProductName, poQty, UnitNotSold(mapping.Uom)), null);
        }

        return Price(line, buyerPart, quote, mapping, poQty);
    }

    private (MappedLine Line, LineVariance? Variance) Price(PurchaseOrderLine850 line, string buyerPart, ContractQuote quote, UnitMapping mapping, int poQty)
    {
        string uom = mapping.Uom;
        int qty = poQty * mapping.Factor;
        decimal poPrice = mapping.Factor > 1 ? Math.Round(line.UnitPrice / mapping.Factor, 4, MidpointRounding.ToEven) : line.UnitPrice;
        decimal contract = quote.UnitPrice;
        string? conversion = mapping.Factor > 1
            ? $"{poQty} {line.Uom.Trim()} converted to {qty} {uom} (factor {mapping.Factor.ToString(CultureInfo.InvariantCulture)})"
            : null;

        if (contract <= 0m)
        {
            return (Rejected(line, buyerPart, quote.ProductId, quote.ProductName, poQty, "no contract price"), null);
        }

        decimal exactPercent = (poPrice - contract) / contract * 100m;
        decimal variance = Round(exactPercent);
        decimal impact = Round((poPrice - contract) * qty);
        bool within = IsWithinTolerance(exactPercent);
        LineStatus plainStatus = conversion is null ? LineStatus.Accepted : LineStatus.QuantityChanged;

        MappedLine Build(LineStatus status, decimal? unitPrice, string? reason) => new(
            line.LineNumber, buyerPart, quote.ProductId, quote.ProductName, uom, qty, line.UnitPrice, contract, unitPrice, status, reason, variance, impact, within, line.Qty, line.Uom);

        LineVariance Row(string action) => new(
            line.LineNumber, buyerPart, quote.ProductId, qty, uom, poPrice, contract, variance, impact, action, within);

        if (poPrice == contract)
        {
            return (Build(plainStatus, poPrice, conversion), null);
        }

        string priceNote = $"{PriceVariance}: PO {Money(poPrice)} against contract {Money(contract)} ({variance.ToString("0.##", CultureInfo.InvariantCulture)}%)";
        string both = conversion is null ? priceNote : $"{conversion}; {priceNote}";
        if (within)
        {
            return profile.ResolvedWithinTolerancePrice == WithinTolerancePrices.Contract
                ? (Build(LineStatus.PriceChanged, contract, $"{both}; within tolerance, acknowledged at the contract price"), Row(VarianceActions.Accepted))
                : (Build(plainStatus, poPrice, conversion), Row(VarianceActions.Accepted));
        }

        return profile.PriceVarianceAction switch
        {
            VarianceActions.AcceptAtContract => (Build(LineStatus.PriceChanged, contract, $"{both}; accepted at the contract price"), Row(VarianceActions.AcceptAtContract)),
            VarianceActions.RejectLine => (Build(LineStatus.Rejected, null, PriceVariance), Row(VarianceActions.RejectLine)),
            _ => (Build(plainStatus, poPrice, $"{both}; held for review"), Row(VarianceActions.Hold)),
        };
    }

    private MappedLine Rejected(PurchaseOrderLine850 line, string buyerPart, string? productId, string? productName, int qty, string reason) => new(
        line.LineNumber, buyerPart, productId, productName, null, qty, line.UnitPrice, null, null, LineStatus.Rejected, reason, null, null, null, line.Qty, line.Uom);

    private bool IsWithinTolerance(decimal variancePercent) => Math.Abs(variancePercent) <= profile.PriceTolerancePercent;

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.ToEven);

    private static string Money(decimal value) => value.ToString("0.00##", CultureInfo.InvariantCulture);

    private static int WholeQuantity(decimal qty) =>
        qty is > 0 and <= int.MaxValue ? (int)decimal.Truncate(qty) : 0;
}
