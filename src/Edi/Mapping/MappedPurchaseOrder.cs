namespace DealerQuoteToOrder.Edi.Mapping;

/// <summary>A purchase order mapped to our customer, ship-to, catalog and prices.</summary>
/// <param name="CustomerId">The partner's customer.</param>
/// <param name="ShipToId">Our ship-to id; null when the location could not be resolved.</param>
/// <param name="ShipToError">Why the ship-to could not be resolved.</param>
/// <param name="RequestedDeliveryDate">DTM*002 as a date, when present and valid.</param>
/// <param name="Lines">One per PO line, in order.</param>
/// <param name="Hold">True when the profile's action is <c>hold</c> and a line is beyond tolerance: no order, no 855.</param>
/// <param name="AcknowledgmentType">BAK02: <c>AD</c> every line accepted, <c>AC</c> some changed or rejected, <c>RJ</c> nothing accepted.</param>
/// <param name="Variances">One entry per mapped line whose price differs from the contract.</param>
public sealed record MappedPurchaseOrder(
    string CustomerId,
    string? ShipToId,
    string? ShipToError,
    DateOnly? RequestedDeliveryDate,
    IReadOnlyList<MappedLine> Lines,
    bool Hold,
    string AcknowledgmentType,
    IReadOnlyList<LineVariance> Variances)
{
    /// <summary>The lines that become order lines: every line that is not rejected.</summary>
    public IEnumerable<MappedLine> OrderLines => Lines.Where(line => line.Status != LineStatus.Rejected);
}
