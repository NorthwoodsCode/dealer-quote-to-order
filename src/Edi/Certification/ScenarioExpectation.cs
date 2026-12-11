namespace DealerQuoteToOrder.Edi.Certification;

/// <summary>What a certification scenario must produce, derived from the partner's profile.</summary>
/// <param name="Ack997Status">AK901: <c>A</c>, <c>E</c> or <c>R</c>.</param>
/// <param name="Ak502Code">The AK502 code the 997 must carry, when the scenario expects one.</param>
/// <param name="Ack855Type">BAK02 of the 855, or null when no 855 is sent.</param>
/// <param name="LineCodes">The ACK01 code of each PO line in the 855, in order; empty when no 855 is sent.</param>
/// <param name="DocumentStatus">The inbound 850's final status: <c>Ordered</c>, <c>Held</c>, <c>Duplicate</c> or <c>Rejected</c>.</param>
/// <param name="OrderLineCount">Lines on the order created; 0 when none is.</param>
public sealed record ScenarioExpectation(
    string Ack997Status,
    string? Ak502Code,
    string? Ack855Type,
    IReadOnlyList<string> LineCodes,
    string DocumentStatus,
    int OrderLineCount)
{
    /// <summary>True when an order must exist afterwards.</summary>
    public bool ExpectsOrder => OrderLineCount > 0;
}
