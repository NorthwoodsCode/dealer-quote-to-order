namespace DealerQuoteToOrder.Edi.Documents;

/// <summary>What the 810 writer needs to describe one invoice.</summary>
/// <param name="InvoiceNumber">BIG02.</param>
/// <param name="InvoicedAt">BIG01.</param>
/// <param name="PoNumber">BIG04.</param>
/// <param name="PoDate">BIG03, CCYYMMDD.</param>
/// <param name="OrderNumber">Our order number (REF*VN).</param>
/// <param name="ShipToLocationCode">The partner's code for the ship-to (N104 of N1*ST).</param>
/// <param name="ShipToName">N102 of N1*ST.</param>
/// <param name="BillToId">N104 of N1*BT, the partner's customer id.</param>
/// <param name="BillToName">N102 of N1*BT.</param>
/// <param name="RemitToName">N102 of N1*RE: our name.</param>
/// <param name="ShippedAt">DTM*011.</param>
/// <param name="Amount">The invoice total; TDS carries it in cents.</param>
/// <param name="Lines">One IT1 each.</param>
public sealed record InvoiceDocument(
    string InvoiceNumber,
    DateTimeOffset InvoicedAt,
    string PoNumber,
    string PoDate,
    string OrderNumber,
    string ShipToLocationCode,
    string ShipToName,
    string BillToId,
    string BillToName,
    string RemitToName,
    DateTimeOffset ShippedAt,
    decimal Amount,
    IReadOnlyList<InvoiceLine> Lines);
