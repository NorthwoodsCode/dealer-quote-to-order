using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Envelope;

/// <summary>An interchange: ISA, its functional groups and IEA.</summary>
/// <param name="Header">The ISA segment.</param>
/// <param name="Trailer">The IEA segment; null when the interchange was never closed.</param>
/// <param name="Groups">The functional groups.</param>
public sealed record Interchange(Segment Header, Segment? Trailer, IReadOnlyList<FunctionalGroup> Groups)
{
    /// <summary>ISA13, trimmed.</summary>
    public string ControlNumber => Header.Element(13).Trim();

    /// <summary>ISA06, trimmed.</summary>
    public string SenderId => Header.Element(6).Trim();

    /// <summary>ISA08, trimmed.</summary>
    public string ReceiverId => Header.Element(8).Trim();
}
