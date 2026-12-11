using DealerQuoteToOrder.Edi.Documents;
using DealerQuoteToOrder.Edi.Mapping;
using DealerQuoteToOrder.Edi.Partners;
using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Acknowledgments;

/// <summary>
/// Writes the 855 purchase order acknowledgment: <c>BAK</c> (<c>AD</c>, <c>AC</c> or <c>RJ</c>), one <c>PO1</c> per original line as
/// we accept it followed by its <c>ACK</c> (<c>IA</c>, <c>IP</c>, <c>IQ</c>, <c>IR</c>; a rejected line adds <c>REF*ZZ</c> with the reason),
/// <c>CTT</c>, wrapped in an interchange of group <c>PR</c>.
/// </summary>
public static class Ack855Writer
{
    /// <summary>Writes the acknowledgment.</summary>
    /// <param name="order">The 850 being acknowledged.</param>
    /// <param name="mapping">How it was mapped; <see cref="MappedPurchaseOrder.AcknowledgmentType"/> becomes BAK02.</param>
    /// <param name="ourOrderNumber">Our order number for BAK08; null when no order was created.</param>
    /// <param name="profile">The partner the 855 goes to.</param>
    /// <param name="numbers">Control numbers for this interchange.</param>
    /// <param name="now">The moment to stamp; BAK04 is its date.</param>
    public static string Write(PurchaseOrder850 order, MappedPurchaseOrder mapping, string? ourOrderNumber, PartnerProfile profile, ControlNumbers numbers, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(mapping);
        ArgumentNullException.ThrowIfNull(profile);

        List<SegmentSpec> body = [];
        string[] bak = ["00", mapping.AcknowledgmentType, order.PoNumber, EdiFormat.Date(now)];
        body.Add(new SegmentSpec("BAK", ourOrderNumber is null ? bak : [.. bak, string.Empty, string.Empty, string.Empty, ourOrderNumber]));

        foreach (MappedLine line in mapping.Lines)
        {
            bool rejected = line.Status == LineStatus.Rejected;
            string qty = rejected ? EdiFormat.Quantity(line.PoQty) : EdiFormat.Whole(line.Qty);
            string uom = rejected ? line.PoUom : line.Uom ?? line.PoUom;
            string price = EdiFormat.Price(line.UnitPrice ?? line.PoUnitPrice);

            List<string> ids = ["BP", line.BuyerPartNumber];
            if (line.ProductId is not null)
            {
                ids.AddRange(["VP", line.ProductId]);
            }

            body.Add(new SegmentSpec("PO1", [line.PoLineNumber, qty, uom, price, string.Empty, .. ids]));
            body.Add(new SegmentSpec("ACK", line.Status.ToAckCode(), qty, uom));
            if (rejected && line.Reason is not null)
            {
                body.Add(new SegmentSpec("REF", "ZZ", line.Reason));
            }
        }

        body.Add(new SegmentSpec("CTT", EdiFormat.Whole(mapping.Lines.Count)));
        return InterchangeBuilder.ToPartner(profile).Build("PR", "855", body, numbers, now);
    }
}
