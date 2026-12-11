using DealerQuoteToOrder.Edi.Partners;
using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Documents;

/// <summary>
/// Writes the 810 invoice: <c>BIG</c>, <c>REF*VN</c>, the <c>N1</c> parties (ship-to <c>ST</c>, bill-to <c>BT</c>, remit-to <c>RE</c>),
/// <c>ITD</c> terms from the profile, <c>DTM*011</c>, one <c>IT1</c> per line, <c>TDS</c> (total in cents), <c>CTT</c>. Group <c>IN</c>.
/// </summary>
public static class Invoice810Writer
{
    /// <summary>Writes the invoice.</summary>
    /// <param name="invoice">The invoice.</param>
    /// <param name="profile">The partner the invoice goes to; supplies the terms.</param>
    /// <param name="numbers">Control numbers for this interchange.</param>
    /// <param name="now">The moment to stamp.</param>
    public static string Write(InvoiceDocument invoice, PartnerProfile profile, ControlNumbers numbers, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        ArgumentNullException.ThrowIfNull(profile);

        InvoiceSettings terms = profile.Invoice;
        List<SegmentSpec> body =
        [
            new("BIG", EdiFormat.Date(invoice.InvoicedAt), invoice.InvoiceNumber, invoice.PoDate, invoice.PoNumber, string.Empty, string.Empty, "DI"),
            new("REF", "VN", invoice.OrderNumber),
            new("N1", "ST", invoice.ShipToName, "92", invoice.ShipToLocationCode),
            new("N1", "BT", invoice.BillToName, "92", invoice.BillToId),
            new("N1", "RE", invoice.RemitToName),
            new(
                "ITD",
                "01",
                "3",
                EdiFormat.Percent(terms.TermsDiscountPercent),
                string.Empty,
                EdiFormat.Whole(terms.TermsDiscountDays),
                string.Empty,
                EdiFormat.Whole(terms.TermsNetDays)),
            new("DTM", "011", EdiFormat.Date(invoice.ShippedAt)),
        ];

        for (int index = 0; index < invoice.Lines.Count; index++)
        {
            InvoiceLine line = invoice.Lines[index];
            body.Add(new SegmentSpec(
                "IT1",
                EdiFormat.Whole(index + 1),
                EdiFormat.Whole(line.Qty),
                line.Uom,
                EdiFormat.Price(line.UnitPrice),
                string.Empty,
                "BP",
                line.BuyerPartNumber,
                "VP",
                line.ProductId));
        }

        body.Add(new SegmentSpec("TDS", EdiFormat.Whole((long)Math.Round(invoice.Amount * 100m, 0, MidpointRounding.AwayFromZero))));
        body.Add(new SegmentSpec("CTT", EdiFormat.Whole(invoice.Lines.Count)));
        return InterchangeBuilder.ToPartner(profile).Build("IN", "810", body, numbers, now);
    }
}
