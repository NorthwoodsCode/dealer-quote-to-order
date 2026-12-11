using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Envelope;

/// <summary>One functional group: GS, its transaction sets and GE.</summary>
/// <param name="Header">The GS segment.</param>
/// <param name="Trailer">The GE segment; null when the group was never closed.</param>
/// <param name="Sets">The transaction sets in the group.</param>
public sealed record FunctionalGroup(Segment Header, Segment? Trailer, IReadOnlyList<TransactionSet> Sets)
{
    /// <summary>GS01, for example <c>PO</c>.</summary>
    public string FunctionalId => Header.Element(1);

    /// <summary>GS06.</summary>
    public string ControlNumber => Header.Element(6);

    /// <summary>GS08, the X12 version.</summary>
    public string Version => Header.Element(8);
}
