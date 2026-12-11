using System.Globalization;
using DealerQuoteToOrder.Edi.Envelope;
using DealerQuoteToOrder.Edi.Partners;
using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Acknowledgments;

/// <summary>
/// Writes the 997 functional acknowledgment for an envelope check: <c>AK1</c>, then per transaction set <c>AK2</c>, any <c>AK3</c>
/// notes and <c>AK5</c>, then <c>AK9</c>, wrapped in an interchange addressed back to the partner (group <c>FA</c>).
/// </summary>
public static class Ack997Writer
{
    /// <summary>Writes the acknowledgment.</summary>
    /// <param name="validation">The envelope check to report.</param>
    /// <param name="profile">The partner the 997 goes to; supplies ids, qualifiers and delimiters.</param>
    /// <param name="numbers">Control numbers for the acknowledgment's own envelope.</param>
    /// <param name="now">The moment to stamp.</param>
    public static string Write(EnvelopeValidation validation, PartnerProfile profile, ControlNumbers numbers, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(validation);
        ArgumentNullException.ThrowIfNull(profile);

        List<SegmentSpec> body = [];
        if (validation.Groups.Count == 0)
        {
            body.Add(new SegmentSpec("AK1", "PO", "0"));
            body.Add(new SegmentSpec("AK9", "R", "0", "0", "0", "6"));
        }

        foreach (GroupValidation group in validation.Groups)
        {
            body.Add(new SegmentSpec("AK1", group.Group.FunctionalId, group.Group.ControlNumber));
            foreach (TransactionSetValidation set in group.Sets)
            {
                body.Add(new SegmentSpec("AK2", set.Set.Id, set.Set.ControlNumber));
                body.AddRange(set.Notes.Select(note => new SegmentSpec("AK3", note.SegmentId, Number(note.Position), string.Empty, note.Code)));
                body.Add(new SegmentSpec("AK5", [set.Status.ToCode(), .. set.Codes]));
            }

            body.Add(new SegmentSpec(
                "AK9",
                [group.Code, Number(group.Included), Number(group.Sets.Count), Number(group.Accepted), .. group.Codes]));
        }

        return InterchangeBuilder.ToPartner(profile).Build("FA", "997", body, numbers, now);
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
