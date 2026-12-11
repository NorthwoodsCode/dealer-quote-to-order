using System.Globalization;
using DealerQuoteToOrder.Edi.Documents;
using DealerQuoteToOrder.Edi.Partners;
using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Envelope;

/// <summary>
/// Checks an interchange's envelope and its transaction sets and says what the 997 must report. It never throws: every problem
/// becomes a <see cref="ValidationError"/> with its X12 code. Transaction-set codes (AK502): 1 not supported, 2 trailer missing,
/// 3 ST and SE control numbers differ, 4 SE count wrong, 5 one or more segments in error. Group codes (AK905): 1 functional id
/// not supported, 2 version not supported, 3 GE missing, 4 GS and GE control numbers differ, 5 GE count wrong, 6 control number
/// syntax. Interchange problems (ISA13 against IEA02, IEA01, unknown sender or receiver) reject everything and report AK905 6.
/// </summary>
public static class EnvelopeValidator
{
    private const string PurchaseOrderFunctionalId = "PO";
    private const string PurchaseOrderSet = "850";
    private const string DefaultVersion = "004010";
    private const int MaxCodes = 5;

    /// <summary>Validates the segments of one interchange.</summary>
    /// <param name="segments">All segments, the ISA first.</param>
    /// <param name="profile">The partner profile; null skips the sender, receiver, version and required-segment checks that need one.</param>
    public static EnvelopeValidation Validate(IReadOnlyList<Segment> segments, PartnerProfile? profile)
    {
        ArgumentNullException.ThrowIfNull(segments);
        Interchange? interchange = InterchangeParser.Parse(segments);
        if (interchange is null)
        {
            return new EnvelopeValidation(
                ValidationStatus.Rejected,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                [new ValidationError("READER", "The text does not start with an ISA segment.")],
                null,
                []);
        }

        List<ValidationError> errors = [];
        CheckInterchange(interchange, profile, errors);
        bool interchangeRejected = errors.Count > 0;

        List<GroupValidation> groups = [];
        foreach (FunctionalGroup group in interchange.Groups)
        {
            groups.Add(ValidateGroup(group, profile, interchangeRejected, errors));
        }

        ValidationStatus status = interchangeRejected || groups.Count == 0 ? ValidationStatus.Rejected : Overall(groups);
        FunctionalGroup? firstGroup = interchange.Groups.FirstOrDefault();
        return new EnvelopeValidation(
            status,
            interchange.ControlNumber,
            firstGroup?.ControlNumber ?? string.Empty,
            firstGroup?.Sets.FirstOrDefault()?.ControlNumber ?? string.Empty,
            interchange.SenderId,
            interchange.ReceiverId,
            errors,
            interchange,
            groups);
    }

    private static ValidationStatus Overall(List<GroupValidation> groups)
    {
        if (groups.All(group => group.Status == ValidationStatus.Rejected))
        {
            return ValidationStatus.Rejected;
        }

        return groups.All(group => group.Status == ValidationStatus.Accepted) ? ValidationStatus.Accepted : ValidationStatus.AcceptedWithErrors;
    }

    private static void CheckInterchange(Interchange interchange, PartnerProfile? profile, List<ValidationError> errors)
    {
        Segment isa = interchange.Header;
        if (interchange.Trailer is null)
        {
            errors.Add(new ValidationError("IEA01", "The IEA segment is missing.", "IEA", isa.Position));
        }
        else
        {
            Segment iea = interchange.Trailer;
            if (iea.Element(2).Trim() != interchange.ControlNumber)
            {
                errors.Add(new ValidationError("ISA13", $"ISA13 '{interchange.ControlNumber}' does not match IEA02 '{iea.Element(2).Trim()}'.", "IEA", iea.Position));
            }

            if (iea.Element(1) != interchange.Groups.Count.ToString(CultureInfo.InvariantCulture))
            {
                errors.Add(new ValidationError("IEA01", $"IEA01 says {iea.Element(1)} functional groups; the interchange has {interchange.Groups.Count}.", "IEA", iea.Position));
            }
        }

        if (interchange.Groups.Count == 0)
        {
            errors.Add(new ValidationError("IEA01", "The interchange holds no functional group.", "ISA", isa.Position));
        }

        if (profile is null)
        {
            return;
        }

        if (interchange.SenderId != profile.Interchange.PartnerId)
        {
            errors.Add(new ValidationError("ISA06", $"Sender '{interchange.SenderId}' is not the partner '{profile.Interchange.PartnerId}'.", "ISA", isa.Position));
        }

        if (interchange.ReceiverId != profile.Interchange.OurId)
        {
            errors.Add(new ValidationError("ISA08", $"Receiver '{interchange.ReceiverId}' is not '{profile.Interchange.OurId}'.", "ISA", isa.Position));
        }
    }

    private static GroupValidation ValidateGroup(FunctionalGroup group, PartnerProfile? profile, bool interchangeRejected, List<ValidationError> errors)
    {
        List<string> codes = [];
        void Fail(string code, string message, Segment segment)
        {
            codes.Add(code);
            errors.Add(new ValidationError(code, message, segment.Id, segment.Position));
        }

        if (group.FunctionalId != PurchaseOrderFunctionalId)
        {
            Fail("1", $"Functional id '{group.FunctionalId}' is not supported; expected {PurchaseOrderFunctionalId}.", group.Header);
        }

        string expectedVersion = profile?.Version ?? DefaultVersion;
        if (group.Version != expectedVersion)
        {
            Fail("2", $"Version '{group.Version}' is not supported; expected {expectedVersion}.", group.Header);
        }

        if (group.ControlNumber.Length is 0 or > 9 || !group.ControlNumber.All(char.IsAsciiDigit))
        {
            Fail("6", $"Group control number '{group.ControlNumber}' must be 1 to 9 digits.", group.Header);
        }

        if (group.Trailer is null)
        {
            Fail("3", "The GE segment is missing.", group.Header);
        }
        else
        {
            if (group.Trailer.Element(2) != group.ControlNumber)
            {
                Fail("4", $"GS06 '{group.ControlNumber}' does not match GE02 '{group.Trailer.Element(2)}'.", group.Trailer);
            }

            if (group.Trailer.Element(1) != group.Sets.Count.ToString(CultureInfo.InvariantCulture))
            {
                Fail("5", $"GE01 says {group.Trailer.Element(1)} transaction sets; the group has {group.Sets.Count}.", group.Trailer);
            }
        }

        bool groupRejected = codes.Count > 0 || interchangeRejected;
        List<TransactionSetValidation> sets = [.. group.Sets.Select(set => ValidateSet(set, profile, errors, groupRejected))];
        if (interchangeRejected)
        {
            codes.Add("6");
        }

        int included = group.Trailer is not null && int.TryParse(group.Trailer.Element(1), NumberStyles.None, CultureInfo.InvariantCulture, out int declared) ? declared : group.Sets.Count;
        return new GroupValidation(group, GroupStatus(sets, groupRejected), [.. codes.Distinct().Take(MaxCodes)], sets, included);
    }

    private static ValidationStatus GroupStatus(List<TransactionSetValidation> sets, bool groupRejected)
    {
        if (groupRejected || sets.Count == 0 || sets.All(set => set.Status == ValidationStatus.Rejected))
        {
            return ValidationStatus.Rejected;
        }

        return sets.All(set => set.Status == ValidationStatus.Accepted) ? ValidationStatus.Accepted : ValidationStatus.AcceptedWithErrors;
    }

    private static TransactionSetValidation ValidateSet(TransactionSet set, PartnerProfile? profile, List<ValidationError> errors, bool groupRejected)
    {
        List<string> codes = [];
        List<SegmentNote> notes = [];
        bool rejected = groupRejected;

        void Fail(string code, string message, Segment? segment)
        {
            codes.Add(code);
            rejected = true;
            errors.Add(new ValidationError(code, message, segment?.Id, segment?.Position));
        }

        if (set.Id != PurchaseOrderSet)
        {
            Fail("1", $"Transaction set '{set.Id}' is not supported; expected {PurchaseOrderSet}.", set.Header);
            return new TransactionSetValidation(set, ValidationStatus.Rejected, codes, notes);
        }

        if (set.Trailer is null)
        {
            Fail("2", "The SE segment is missing.", set.Header);
        }
        else
        {
            if (set.Trailer.Element(2) != set.ControlNumber)
            {
                Fail("3", $"ST02 '{set.ControlNumber}' does not match SE02 '{set.Trailer.Element(2)}'.", set.Trailer);
            }

            if (set.Trailer.Element(1) != set.Segments.Count.ToString(CultureInfo.InvariantCulture))
            {
                Fail("4", $"SE01 says {set.Trailer.Element(1)} segments; the set has {set.Segments.Count}.", set.Trailer);
            }
        }

        bool segmentsInError = false;
        foreach (SegmentNote note in PurchaseOrder850Reader.Read(set, profile).Notes)
        {
            notes.Add(note);
            segmentsInError = true;
            errors.Add(new ValidationError("5", note.Message, note.SegmentId, set.Segments.ElementAtOrDefault(note.Position - 1)?.Position));
            rejected |= note.Code == "3";
        }

        if (segmentsInError)
        {
            codes.Add("5");
        }

        ValidationStatus status = rejected ? ValidationStatus.Rejected : segmentsInError ? ValidationStatus.AcceptedWithErrors : ValidationStatus.Accepted;
        return new TransactionSetValidation(set, status, [.. codes.Distinct().Take(MaxCodes)], notes);
    }
}
