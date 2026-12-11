using DealerQuoteToOrder.Edi.Envelope;

namespace DealerQuoteToOrder.Edi.Documents;

/// <summary>The result of reading an 850: the order and the segment problems the 997 must report.</summary>
/// <param name="Order">The parsed order; fields of segments that are absent are empty.</param>
/// <param name="Notes">Missing required segments (code 3) and unrecognized segments (code 1), in the order found.</param>
public sealed record PurchaseOrderReading(PurchaseOrder850 Order, IReadOnlyList<SegmentNote> Notes);
