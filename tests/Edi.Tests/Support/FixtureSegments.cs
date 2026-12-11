using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Tests.Support;

/// <summary>
/// A convenience for tests only: splits default-delimiter text on <c>~</c> and <c>*</c> so the envelope, 850 reader, mapper, writer
/// and golden tests run while the hand-written <c>SegmentReader.Split</c> does not exist. It is NOT a reader (no ISA check, no
/// delimiter detection, no error handling) and must never be used outside tests. Blank lines are dropped.
/// </summary>
internal static class FixtureSegments
{
    public static IReadOnlyList<Segment> Split(string text)
    {
        List<Segment> segments = [];
        foreach (string raw in text.Split('~'))
        {
            string line = raw.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            string[] parts = line.Split('*');
            segments.Add(new Segment(segments.Count + 1, parts[0], parts[1..]));
        }

        return segments;
    }
}
