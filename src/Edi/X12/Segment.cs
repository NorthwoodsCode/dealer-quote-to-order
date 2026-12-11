namespace DealerQuoteToOrder.Edi.X12;

/// <summary>One X12 segment: its id and the elements that follow it, as written.</summary>
/// <param name="Position">One-based position of the segment in the interchange, counting the ISA as 1.</param>
/// <param name="Id">The segment id, the text before the first element separator (for example <c>PO1</c>).</param>
/// <param name="Elements">The elements after the id, in order, empty strings kept so positions stay stable; component separators are left inside.</param>
public sealed record Segment(int Position, string Id, IReadOnlyList<string> Elements)
{
    /// <summary>Returns element <paramref name="index"/> in X12 numbering (1 is the first element after the id), or an empty string when the segment is shorter.</summary>
    /// <param name="index">One-based element index, as in <c>BEG03</c>.</param>
    public string Element(int index) =>
        index >= 1 && index <= Elements.Count ? Elements[index - 1] : string.Empty;

    /// <summary>Splits element <paramref name="index"/> at the component separator; a missing element gives an empty array.</summary>
    /// <param name="index">One-based element index.</param>
    /// <param name="delimiters">The interchange's delimiters.</param>
    public string[] Components(int index, Delimiters delimiters)
    {
        ArgumentNullException.ThrowIfNull(delimiters);
        string value = Element(index);
        return value.Length == 0 ? [] : value.Split(delimiters.Component);
    }

    /// <summary>The number of elements after the id.</summary>
    public int Count => Elements.Count;
}
