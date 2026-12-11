using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Envelope;

/// <summary>One transaction set: the segments from ST to SE.</summary>
/// <param name="Header">The ST segment.</param>
/// <param name="Trailer">The SE segment; null when the set was never closed.</param>
/// <param name="Segments">ST, the body and SE (when present), in order.</param>
public sealed record TransactionSet(Segment Header, Segment? Trailer, IReadOnlyList<Segment> Segments)
{
    /// <summary>ST01, for example <c>850</c>.</summary>
    public string Id => Header.Element(1);

    /// <summary>ST02.</summary>
    public string ControlNumber => Header.Element(2);
}
