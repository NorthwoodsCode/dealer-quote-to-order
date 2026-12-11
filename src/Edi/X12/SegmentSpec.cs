namespace DealerQuoteToOrder.Edi.X12;

/// <summary>A segment about to be written: its id and its elements exactly as they should appear, trailing empty elements included.</summary>
/// <param name="Id">The segment id.</param>
/// <param name="Elements">The elements after the id.</param>
public sealed record SegmentSpec(string Id, params string[] Elements);
