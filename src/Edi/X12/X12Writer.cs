namespace DealerQuoteToOrder.Edi.X12;

/// <summary>
/// Writes segments with the delimiters it is given. Elements are written exactly as supplied (nothing is trimmed). A delimiter
/// character or a line break inside a value would corrupt the document, so each is replaced by a space.
/// </summary>
/// <param name="delimiters">The separators of the interchange being written.</param>
public sealed class X12Writer(Delimiters delimiters)
{
    private readonly Delimiters delimiters = delimiters ?? throw new ArgumentNullException(nameof(delimiters));

    /// <summary>Writes one segment, terminator included.</summary>
    /// <param name="spec">The segment id and elements.</param>
    public string Segment(SegmentSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        return Clean(spec.Id) + string.Concat(spec.Elements.Select(element => delimiters.Element + Clean(element))) + delimiters.Segment;
    }

    /// <summary>Joins written segments, one per line, each line ending in a line feed.</summary>
    /// <param name="segments">Segment texts from <see cref="Segment"/>.</param>
    public static string Document(IEnumerable<string> segments)
    {
        ArgumentNullException.ThrowIfNull(segments);
        return string.Concat(segments.Select(segment => segment + "\n"));
    }

    private string Clean(string value)
    {
        char[] cleaned = [.. value.Select(character =>
            character == delimiters.Element || character == delimiters.Component || character == delimiters.Segment || character is '\r' or '\n' ? ' ' : character)];
        return new string(cleaned);
    }
}
