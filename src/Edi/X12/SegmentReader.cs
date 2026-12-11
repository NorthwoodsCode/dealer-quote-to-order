namespace DealerQuoteToOrder.Edi.X12;

/// <summary>
/// Turns X12 text into segments. The delimiters come from the ISA segment, whose layout is fixed:
/// the element separator is the character after <c>ISA</c>, the component separator is at index 104
/// and the segment terminator at index 105, so a well-formed ISA is always 106 characters long.
/// Line breaks after a terminator are tolerated. Nothing here is a regular expression.
/// </summary>
public static class SegmentReader
{
    /// <summary>Length of a well-formed ISA segment including its terminator.</summary>
    public const int IsaLength = 106;

    private const int ElementSeparatorIndex = 3;
    private const int ComponentSeparatorIndex = 104;
    private const int SegmentTerminatorIndex = 105;
    private const int ControlNumberIndex = 90;
    private const int ControlNumberLength = 9;

    // The 16 ISA elements have fixed widths (2, 10, 2, 10, 2, 15, 2, 15, 6, 4, 1, 5, 9, 1, 1, 1), so the separators sit at these indexes.
    private static readonly int[] ElementSeparatorIndexes = [3, 6, 17, 20, 31, 34, 50, 53, 69, 76, 81, 83, 89, 99, 101, 103];

    private static readonly System.Buffers.SearchValues<char> Digits = System.Buffers.SearchValues.Create("0123456789");

    /// <summary>Reads the delimiters an interchange declares, from the first 106 characters of its ISA segment.</summary>
    /// <param name="text">The interchange text, starting with <c>ISA</c>.</param>
    /// <returns>The element, component and segment delimiters.</returns>
    /// <exception cref="EdiFormatException">The text does not start with <c>ISA</c>, is shorter than an ISA segment, or declares delimiters that are not distinct.</exception>
    public static Delimiters ReadDelimiters(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!text.StartsWith("ISA", StringComparison.Ordinal))
        {
            throw new EdiFormatException("The text does not start with an ISA segment.", 0);
        }

        if (text.Length < IsaLength)
        {
            throw new EdiFormatException($"The ISA segment must be {IsaLength} characters long; the text has {text.Length}.", text.Length);
        }

        Delimiters delimiters = new(text[ElementSeparatorIndex], text[ComponentSeparatorIndex], text[SegmentTerminatorIndex]);
        if (!delimiters.AreDistinct)
        {
            throw new EdiFormatException("The element, component and segment delimiters must be three distinct characters.", SegmentTerminatorIndex);
        }

        foreach (int index in ElementSeparatorIndexes)
        {
            if (text[index] != delimiters.Element)
            {
                throw new EdiFormatException($"The ISA segment is fixed width: an element separator is expected at position {index}, so the segment is not {IsaLength} characters wide.", index);
            }
        }

        if (!text.AsSpan(ControlNumberIndex, ControlNumberLength).ContainsAnyExcept(Digits))
        {
            return delimiters;
        }

        throw new EdiFormatException($"ISA13 must be {ControlNumberLength} digits.", ControlNumberIndex);
    }

    /// <summary>Reads every segment of an interchange, taking the delimiters from its ISA segment.</summary>
    /// <param name="text">The whole interchange text.</param>
    /// <returns>The segments in order, the ISA first.</returns>
    /// <exception cref="EdiFormatException">The ISA cannot be read, or the text breaks a rule of <see cref="Split"/>.</exception>
    public static IReadOnlyList<Segment> Read(string text)
    {
        Delimiters delimiters = ReadDelimiters(text);
        return Split(text, delimiters);
    }

    /// <summary>
    /// The core loop: splits <paramref name="text"/> into segments and elements using <paramref name="delimiters"/>.
    /// Walks the text once, character by character, without regular expressions and without <see cref="string.Split(char[])"/>.
    /// Rules, each pinned by a test in <c>SegmentReaderTests</c>:
    /// <list type="bullet">
    /// <item>An element separator ends the current element; a segment terminator ends the current segment. The first element of a segment is its id and is not part of <see cref="Segment.Elements"/>.</item>
    /// <item>Empty elements are kept as empty strings (two separators in a row), so element positions stay stable; trailing empty elements are kept as written.</item>
    /// <item>Element content is kept exactly as written: no trimming. ISA fields are fixed width and padded with spaces.</item>
    /// <item>Component separators are left inside the element; <see cref="Segment.Components"/> splits them on demand.</item>
    /// <item>After a segment terminator, carriage returns, line feeds, tabs and spaces are skipped before the next segment, so a file with one segment per line reads the same as one long line.</item>
    /// <item>Segments are numbered from 1 in the order they appear.</item>
    /// <item>Text after the last terminator that is not whitespace means the last segment has no terminator: <see cref="EdiFormatException"/>. A terminator with no id before it is an empty segment: <see cref="EdiFormatException"/>.</item>
    /// </list>
    /// </summary>
    /// <param name="text">The interchange text.</param>
    /// <param name="delimiters">The delimiters the ISA declared.</param>
    /// <returns>The segments in order.</returns>
    /// <exception cref="EdiFormatException">An unterminated or empty segment.</exception>
    public static IReadOnlyList<Segment> Split(string text, Delimiters delimiters)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(delimiters);

        List<Segment> segments = [];
        List<string> elements = [];
        System.Text.StringBuilder current = new();
        bool inSegment = false;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (!inSegment)
            {
                if (c is '\r' or '\n' or '\t' or ' ')
                {
                    continue;
                }

                if (c == delimiters.Segment)
                {
                    throw new EdiFormatException("Empty segment: a terminator with no segment before it.", i);
                }

                inSegment = true;
            }

            if (c == delimiters.Element)
            {
                elements.Add(current.ToString());
                current.Clear();
            }
            else if (c == delimiters.Segment)
            {
                elements.Add(current.ToString());
                current.Clear();
                if (elements[0].Length == 0)
                {
                    throw new EdiFormatException("A segment has no id: it starts with an element separator.", i);
                }

                segments.Add(new Segment(segments.Count + 1, elements[0], elements.GetRange(1, elements.Count - 1)));
                elements = [];
                inSegment = false;
            }
            else
            {
                current.Append(c);
            }
        }

        if (inSegment)
        {
            throw new EdiFormatException("The last segment has no terminator.", text.Length);
        }

        return segments;
    }
}
