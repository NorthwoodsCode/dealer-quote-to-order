namespace DealerQuoteToOrder.Edi.Envelope;

/// <summary>A segment-level problem inside a transaction set, written to the 997 as an AK3 segment.</summary>
/// <param name="SegmentId">AK301: the segment id concerned.</param>
/// <param name="Position">AK302: the segment's position in the transaction set, counting ST as 1.</param>
/// <param name="Code">AK304: <c>1</c> unrecognized segment id, <c>3</c> mandatory segment missing.</param>
/// <param name="Message">Plain-language description.</param>
public sealed record SegmentNote(string SegmentId, int Position, string Code, string Message);
