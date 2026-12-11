namespace DealerQuoteToOrder.Edi.Documents;

/// <summary>What the 856 writer needs to describe one shipment. The caller allocates the SSCC-18 numbers; the writer only places them.</summary>
/// <param name="ShipmentId">BSN02, for example <c>S000001</c>.</param>
/// <param name="PoNumber">The partner's PO number (PRF01).</param>
/// <param name="OrderNumber">Our order number (REF*VN).</param>
/// <param name="CarrierCode">TD503.</param>
/// <param name="BillOfLading">REF*BM.</param>
/// <param name="ShippedAt">The ship date (DTM*011).</param>
/// <param name="PackWeightPounds">The weight of each pack; TD1 carries the total.</param>
/// <param name="Ssccs">One SSCC-18 per pack, at least one.</param>
/// <param name="Lines">The order lines; line i goes into pack (i mod pack count).</param>
public sealed record ShipmentNotice(
    string ShipmentId,
    string PoNumber,
    string OrderNumber,
    string CarrierCode,
    string BillOfLading,
    DateTimeOffset ShippedAt,
    decimal PackWeightPounds,
    IReadOnlyList<string> Ssccs,
    IReadOnlyList<ShipmentLine> Lines);
