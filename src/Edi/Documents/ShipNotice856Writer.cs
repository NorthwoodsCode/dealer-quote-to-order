using DealerQuoteToOrder.Edi.Partners;
using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Documents;

/// <summary>
/// Writes the 856 advance ship notice in shipment, order, pack, item hierarchy: <c>BSN</c>, the shipment <c>HL</c> with <c>TD1</c>,
/// <c>TD5</c>, <c>REF*BM</c> and <c>DTM*011</c>, the order <c>HL</c> with <c>PRF</c> and <c>REF*VN</c>, then one pack <c>HL</c> with
/// <c>MAN*GM</c> and an item <c>HL</c> with <c>LIN</c> and <c>SN1</c> per line in it, <c>CTT</c>. Group <c>SH</c>.
/// </summary>
public static class ShipNotice856Writer
{
    /// <summary>Writes the notice.</summary>
    /// <param name="shipment">The shipment.</param>
    /// <param name="profile">The partner the notice goes to.</param>
    /// <param name="numbers">Control numbers for this interchange.</param>
    /// <param name="now">The moment to stamp; BSN03 and BSN04 are its date and time.</param>
    /// <exception cref="ArgumentException">The shipment has no SSCC.</exception>
    public static string Write(ShipmentNotice shipment, PartnerProfile profile, ControlNumbers numbers, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(shipment);
        ArgumentNullException.ThrowIfNull(profile);
        if (shipment.Ssccs.Count == 0)
        {
            throw new ArgumentException("A shipment needs at least one pack.", nameof(shipment));
        }

        int packs = shipment.Ssccs.Count;
        List<SegmentSpec> body =
        [
            new("BSN", "00", shipment.ShipmentId, EdiFormat.Date(now), EdiFormat.Time(now), "0001"),
            new("HL", "1", string.Empty, "S"),
            new("TD1", "CTN25", EdiFormat.Whole(packs), string.Empty, string.Empty, "G", EdiFormat.Weight(shipment.PackWeightPounds * packs), "LB"),
            new("TD5", string.Empty, "2", shipment.CarrierCode, "M"),
            new("REF", "BM", shipment.BillOfLading),
            new("DTM", "011", EdiFormat.Date(shipment.ShippedAt)),
            new("HL", "2", "1", "O"),
            new("PRF", shipment.PoNumber),
            new("REF", "VN", shipment.OrderNumber),
        ];

        int hl = 2;
        for (int pack = 0; pack < packs; pack++)
        {
            int packHl = ++hl;
            body.Add(new SegmentSpec("HL", EdiFormat.Whole(packHl), "2", "P"));
            body.Add(new SegmentSpec("MAN", "GM", shipment.Ssccs[pack]));
            for (int index = pack; index < shipment.Lines.Count; index += packs)
            {
                ShipmentLine line = shipment.Lines[index];
                body.Add(new SegmentSpec("HL", EdiFormat.Whole(++hl), EdiFormat.Whole(packHl), "I"));
                body.Add(new SegmentSpec("LIN", string.Empty, "BP", line.BuyerPartNumber, "VP", line.ProductId));
                body.Add(new SegmentSpec("SN1", string.Empty, EdiFormat.Whole(line.Qty), line.Uom));
            }
        }

        body.Add(new SegmentSpec("CTT", EdiFormat.Whole(hl)));
        return InterchangeBuilder.ToPartner(profile).Build("SH", "856", body, numbers, now);
    }
}
