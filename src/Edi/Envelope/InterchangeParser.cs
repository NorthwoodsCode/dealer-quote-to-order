using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Envelope;

/// <summary>Groups a flat segment list into an interchange, its groups and its transaction sets. A missing trailer closes the open level at the next opener or trailer; nothing here validates.</summary>
public static class InterchangeParser
{
    /// <summary>Builds the envelope structure.</summary>
    /// <param name="segments">All segments, the ISA first.</param>
    /// <returns>The interchange, or null when the list is empty or does not start with an ISA.</returns>
    public static Interchange? Parse(IReadOnlyList<Segment> segments)
    {
        ArgumentNullException.ThrowIfNull(segments);
        if (segments.Count == 0 || segments[0].Id != "ISA")
        {
            return null;
        }

        List<FunctionalGroup> groups = [];
        Segment? interchangeTrailer = null;
        Segment? groupHeader = null;
        List<TransactionSet> sets = [];
        List<Segment>? setSegments = null;

        void CloseSet(Segment? trailer)
        {
            if (setSegments is not null)
            {
                sets.Add(new TransactionSet(setSegments[0], trailer, setSegments));
                setSegments = null;
            }
        }

        void CloseGroup(Segment? trailer)
        {
            CloseSet(null);
            if (groupHeader is not null)
            {
                groups.Add(new FunctionalGroup(groupHeader, trailer, sets));
                sets = [];
                groupHeader = null;
            }
        }

        foreach (Segment segment in segments.Skip(1))
        {
            switch (segment.Id)
            {
                case "GS":
                    CloseGroup(null);
                    groupHeader = segment;
                    break;
                case "ST" when groupHeader is not null:
                    CloseSet(null);
                    setSegments = [segment];
                    break;
                case "SE" when setSegments is not null:
                    setSegments.Add(segment);
                    CloseSet(segment);
                    break;
                case "GE":
                    CloseGroup(segment);
                    break;
                case "IEA":
                    CloseGroup(null);
                    interchangeTrailer = segment;
                    return new Interchange(segments[0], interchangeTrailer, groups);
                default:
                    setSegments?.Add(segment);
                    break;
            }
        }

        CloseGroup(null);
        return new Interchange(segments[0], interchangeTrailer, groups);
    }
}
