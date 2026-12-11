using System.Globalization;
using DealerQuoteToOrder.Edi.Envelope;
using DealerQuoteToOrder.Edi.Partners;
using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Documents;

/// <summary>Reads the segments of an 850 into a <see cref="PurchaseOrder850"/> and reports the segment problems the 997 needs: required segments that are missing and segments this reader does not know.</summary>
public static class PurchaseOrder850Reader
{
    private static readonly HashSet<string> KnownSegments = ["ST", "BEG", "REF", "DTM", "N1", "N3", "N4", "PO1", "PID", "CTT", "SE"];

    /// <summary>Reads one transaction set.</summary>
    /// <param name="set">An 850 transaction set.</param>
    /// <param name="profile">The partner profile whose <c>RequiredSegments</c> are checked; null skips that check.</param>
    /// <returns>The order and the notes.</returns>
    public static PurchaseOrderReading Read(TransactionSet set, PartnerProfile? profile)
    {
        ArgumentNullException.ThrowIfNull(set);

        string purpose = string.Empty, orderType = string.Empty, poNumber = string.Empty, poDate = string.Empty;
        string? requested = null, department = null, shipToCode = null, shipToName = null;
        int? declared = null;
        List<PurchaseOrderLine850> lines = [];
        List<SegmentNote> notes = [];
        PartyAddress? address = null;
        bool inShipTo = false;

        for (int index = 0; index < set.Segments.Count; index++)
        {
            Segment segment = set.Segments[index];
            int position = index + 1;
            if (!KnownSegments.Contains(segment.Id))
            {
                notes.Add(new SegmentNote(segment.Id, position, "1", $"Segment {segment.Id} is not part of the purchase order layout."));
                continue;
            }

            switch (segment.Id)
            {
                case "BEG":
                    (purpose, orderType, poNumber, poDate) = (segment.Element(1), segment.Element(2), segment.Element(3), segment.Element(5));
                    break;
                case "REF" when segment.Element(1) == "DP":
                    department = segment.Element(2);
                    break;
                case "DTM" when segment.Element(1) == "002":
                    requested = segment.Element(2);
                    break;
                case "N1":
                    inShipTo = segment.Element(1) == "ST";
                    if (inShipTo)
                    {
                        (shipToName, shipToCode) = (segment.Element(2), segment.Element(4));
                    }

                    break;
                case "N3" when inShipTo:
                    address = new PartyAddress(segment.Element(1), address?.City ?? string.Empty, address?.State ?? string.Empty, address?.PostalCode ?? string.Empty, address?.Country ?? string.Empty);
                    break;
                case "N4" when inShipTo:
                    address = new PartyAddress(address?.Line1 ?? string.Empty, segment.Element(1), segment.Element(2), segment.Element(3), segment.Element(4));
                    break;
                case "PO1":
                    lines.Add(ReadLine(segment));
                    break;
                case "PID" when lines.Count > 0:
                    lines[^1] = lines[^1] with { Description = segment.Element(5) };
                    break;
                case "CTT":
                    declared = int.TryParse(segment.Element(1), NumberStyles.None, CultureInfo.InvariantCulture, out int count) ? count : null;
                    break;
            }
        }

        if (profile is not null)
        {
            HashSet<string> present = [.. set.Segments.Select(segment => segment.Id)];
            int endPosition = set.Segments.Count + (set.Trailer is null ? 1 : 0);
            foreach (string required in profile.RequiredSegments.Where(id => !present.Contains(id)))
            {
                notes.Add(new SegmentNote(required, endPosition, "3", $"Mandatory segment {required} is missing."));
            }
        }

        PurchaseOrder850 order = new(purpose, orderType, poNumber, poDate, requested, department, shipToCode, shipToName, address, lines, declared);
        return new PurchaseOrderReading(order, notes);
    }

    private static PurchaseOrderLine850 ReadLine(Segment segment)
    {
        Dictionary<string, string> ids = new(StringComparer.Ordinal);
        for (int element = 6; element < segment.Count + 1; element += 2)
        {
            string qualifier = segment.Element(element);
            if (qualifier.Length > 0)
            {
                ids[qualifier] = segment.Element(element + 1);
            }
        }

        return new PurchaseOrderLine850(
            segment.Element(1),
            ParseDecimal(segment.Element(2)),
            segment.Element(3),
            ParseDecimal(segment.Element(4)),
            ids,
            null);
    }

    private static decimal ParseDecimal(string text) =>
        decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal value) ? value : 0m;
}
