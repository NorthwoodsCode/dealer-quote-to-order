using System.Globalization;
using DealerQuoteToOrder.Edi.Documents;
using DealerQuoteToOrder.Edi.Partners;

namespace DealerQuoteToOrder.Edi.Mapping;

/// <summary>
/// Maps a parsed 850 onto our customer, ship-to, catalog, units and contract prices under the partner's profile. Lines are keyed
/// on the buyer part number; units go through the profile's map; prices are compared with the contract price and the profile's
/// variance action decides what happens beyond the tolerance.
/// </summary>
public static class PurchaseOrderMapper
{
    /// <summary>BEG01 of a new, original purchase order; a cancellation, change or replacement is acknowledged <c>RJ</c> and never ordered.</summary>
    public const string OriginalPurpose = "00";

    /// <summary>Maps the order.</summary>
    /// <param name="order">The parsed 850.</param>
    /// <param name="profile">The partner profile.</param>
    /// <param name="items">The partner's item cross-reference.</param>
    /// <param name="prices">Contract prices for the partner's customer.</param>
    /// <param name="shipToByLocationCode">Partner location code to our ship-to id.</param>
    /// <param name="defaultShipToId">The ship-to used when the 850 names none.</param>
    public static MappedPurchaseOrder Map(
        PurchaseOrder850 order,
        PartnerProfile profile,
        ItemCrossReference items,
        IContractPriceSource prices,
        IReadOnlyDictionary<string, string> shipToByLocationCode,
        string defaultShipToId)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(prices);
        ArgumentNullException.ThrowIfNull(shipToByLocationCode);
        ArgumentException.ThrowIfNullOrEmpty(defaultShipToId);

        string? shipToId = string.IsNullOrEmpty(order.ShipToLocationCode)
            ? defaultShipToId
            : shipToByLocationCode.GetValueOrDefault(order.ShipToLocationCode);
        if (shipToId is null)
        {
            return RejectAll(order, profile, $"unknown ship-to location '{order.ShipToLocationCode}'", null, $"Unknown ship-to location code '{order.ShipToLocationCode}'.");
        }

        if (order.Purpose != OriginalPurpose)
        {
            return RejectAll(order, profile, $"purpose code '{order.Purpose}' not supported; only {OriginalPurpose} (original) is ordered", shipToId);
        }

        LineMapper mapper = new(profile, items, prices);
        List<(MappedLine Line, LineVariance? Variance)> mapped = [.. order.Lines.Select(mapper.Map)];
        List<MappedLine> lines = [.. mapped.Select(pair => pair.Line)];
        List<LineVariance> variances = [.. mapped.Where(pair => pair.Variance is not null).Select(pair => pair.Variance!)];
        bool hold = variances.Any(variance => variance.Action == VarianceActions.Hold);

        return new MappedPurchaseOrder(profile.CustomerId, shipToId, null, ParseDate(order.RequestedDeliveryDate), lines, hold, AcknowledgmentFor(lines), variances);
    }

    /// <summary>Builds a mapping in which every line is rejected for one reason and the acknowledgment is <c>RJ</c>. Used for duplicate POs, chain errors and an unresolvable ship-to.</summary>
    /// <param name="order">The parsed 850.</param>
    /// <param name="profile">The partner profile.</param>
    /// <param name="reason">The reason written to the 855 for every line.</param>
    /// <param name="shipToId">The ship-to, when one was resolved.</param>
    /// <param name="shipToError">Why the ship-to could not be resolved, when that is the reason.</param>
    public static MappedPurchaseOrder RejectAll(PurchaseOrder850 order, PartnerProfile profile, string reason, string? shipToId = null, string? shipToError = null)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentException.ThrowIfNullOrEmpty(reason);

        List<MappedLine> lines = [.. order.Lines.Select(line => new MappedLine(
            line.LineNumber,
            line.ProductIds.GetValueOrDefault("BP") ?? string.Empty,
            null,
            null,
            null,
            (int)Math.Clamp(decimal.Truncate(line.Qty), 0, int.MaxValue),
            line.UnitPrice,
            null,
            null,
            LineStatus.Rejected,
            reason,
            null,
            null,
            null,
            line.Qty,
            line.Uom))];
        return new MappedPurchaseOrder(profile.CustomerId, shipToId, shipToError, ParseDate(order.RequestedDeliveryDate), lines, false, "RJ", []);
    }

    private static string AcknowledgmentFor(List<MappedLine> lines)
    {
        if (lines.All(line => line.Status == LineStatus.Rejected))
        {
            return "RJ";
        }

        return lines.All(line => line.Status == LineStatus.Accepted) ? "AD" : "AC";
    }

    private static DateOnly? ParseDate(string? text) =>
        DateOnly.TryParseExact(text, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date) ? date : null;
}
