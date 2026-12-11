using DealerQuoteToOrder.Edi.Envelope;
using DealerQuoteToOrder.Edi.Tests.Support;

namespace DealerQuoteToOrder.Edi.Tests.Envelope;

public sealed class EnvelopeValidatorTests
{
    private static readonly string Clean = TestPartner.Fixture("clean");

    private static EnvelopeValidation Validate(string text, bool withProfile = true) =>
        EnvelopeValidator.Validate(FixtureSegments.Split(text), withProfile ? TestPartner.Profile : null);

    private static string Edit(string from, string to)
    {
        Clean.ShouldContain(from);
        return Clean.Replace(from, to, StringComparison.Ordinal);
    }

    private static string Drop(string line) => Edit(line + "\n", string.Empty);

    [Fact]
    public void A_clean_interchange_is_accepted_and_reports_its_control_numbers_and_parties()
    {
        EnvelopeValidation result = Validate(Clean);

        result.Status.ShouldBe(ValidationStatus.Accepted);
        result.Errors.ShouldBeEmpty();
        (result.InterchangeControlNumber, result.GroupControlNumber, result.TransactionControlNumber).ShouldBe(("000000101", "101", "0001"));
        (result.SenderId, result.ReceiverId).ShouldBe(("BIGBOXDEMO", "NWDEMOSUPPLY"));
        GroupValidation group = result.Groups.Single();
        (group.Code, group.Included, group.Accepted).ShouldBe(("A", 1, 1));
        group.Codes.ShouldBeEmpty();
        result.Sets.Single().Status.ShouldBe(ValidationStatus.Accepted);
    }

    [Fact]
    public void An_SE_count_that_is_wrong_rejects_the_set_with_code_4()
    {
        EnvelopeValidation result = Validate(Edit("SE*13*", "SE*14*"));

        result.Status.ShouldBe(ValidationStatus.Rejected);
        result.Sets.Single().Codes.ShouldBe(["4"]);
        result.Errors.Single().Code.ShouldBe("4");
        result.Errors.Single().SegmentId.ShouldBe("SE");
    }

    [Fact]
    public void ST_and_SE_control_numbers_that_differ_reject_the_set_with_code_3()
    {
        EnvelopeValidation result = Validate(Edit("SE*13*0001", "SE*13*0002"));

        result.Status.ShouldBe(ValidationStatus.Rejected);
        result.Sets.Single().Codes.ShouldBe(["3"]);
    }

    [Fact]
    public void A_missing_SE_rejects_the_set_with_code_2()
    {
        EnvelopeValidation result = Validate(Drop("SE*13*0001~"));

        result.Status.ShouldBe(ValidationStatus.Rejected);
        result.Sets.Single().Codes.ShouldBe(["2"]);
    }

    [Fact]
    public void GS_and_GE_control_numbers_that_differ_reject_the_group_with_code_4()
    {
        EnvelopeValidation result = Validate(Edit("GE*1*101", "GE*1*999"));

        result.Status.ShouldBe(ValidationStatus.Rejected);
        result.Groups.Single().Codes.ShouldBe(["4"]);
        result.Groups.Single().Code.ShouldBe("R");
        result.Sets.Single().Status.ShouldBe(ValidationStatus.Rejected);
    }

    [Fact]
    public void A_GE_count_that_is_wrong_rejects_the_group_with_code_5()
    {
        EnvelopeValidation result = Validate(Edit("GE*1*101", "GE*2*101"));

        result.Groups.Single().Codes.ShouldBe(["5"]);
        result.Status.ShouldBe(ValidationStatus.Rejected);
        result.Groups.Single().Included.ShouldBe(2);
    }

    [Fact]
    public void A_missing_GE_rejects_the_group_with_code_3()
    {
        EnvelopeValidation result = Validate(Drop("GE*1*101~"));

        result.Groups.Single().Codes.ShouldBe(["3"]);
        result.Status.ShouldBe(ValidationStatus.Rejected);
    }

    [Fact]
    public void A_group_control_number_that_is_not_numeric_is_code_6()
    {
        EnvelopeValidation result = Validate(Edit("*101*X*", "*10A1*X*").Replace("GE*1*101", "GE*1*10A1", StringComparison.Ordinal));

        result.Groups.Single().Codes.ShouldBe(["6"]);
    }

    [Fact]
    public void A_functional_id_that_is_not_PO_is_code_1()
    {
        EnvelopeValidation result = Validate(Edit("GS*PO*", "GS*IN*"));

        result.Groups.Single().Codes.ShouldBe(["1"]);
        result.Status.ShouldBe(ValidationStatus.Rejected);
    }

    [Fact]
    public void A_version_other_than_the_profiles_is_code_2()
    {
        EnvelopeValidation result = Validate(Edit("*X*004010~", "*X*003010~"));

        result.Groups.Single().Codes.ShouldBe(["2"]);
    }

    [Fact]
    public void Without_a_profile_the_version_defaults_to_004010_and_sender_and_receiver_are_not_checked()
    {
        EnvelopeValidation result = Validate(Edit("*ZZ*BIGBOXDEMO     ", "*ZZ*SOMEONE ELSE    "), withProfile: false);

        result.Status.ShouldBe(ValidationStatus.Accepted);
    }

    [Fact]
    public void An_ISA13_that_differs_from_IEA02_rejects_the_interchange_and_the_group_reports_6()
    {
        EnvelopeValidation result = Validate(Edit("IEA*1*000000101", "IEA*1*000000999"));

        result.Status.ShouldBe(ValidationStatus.Rejected);
        result.Errors.Select(error => error.Code).ShouldBe(["ISA13"]);
        result.Groups.Single().Codes.ShouldBe(["6"]);
        result.Groups.Single().Accepted.ShouldBe(0);
        result.Sets.Single().Status.ShouldBe(ValidationStatus.Rejected);
    }

    [Fact]
    public void An_IEA_count_that_is_wrong_rejects_the_interchange()
    {
        EnvelopeValidation result = Validate(Edit("IEA*1*", "IEA*2*"));

        result.Errors.Select(error => error.Code).ShouldBe(["IEA01"]);
        result.Status.ShouldBe(ValidationStatus.Rejected);
    }

    [Fact]
    public void A_missing_IEA_rejects_the_interchange()
    {
        EnvelopeValidation result = Validate(Drop("IEA*1*000000101~"));

        result.Errors.Select(error => error.Code).ShouldBe(["IEA01"]);
        result.Status.ShouldBe(ValidationStatus.Rejected);
    }

    [Fact]
    public void A_sender_that_is_not_the_partner_is_rejected_with_ISA06()
    {
        EnvelopeValidation result = Validate(Edit("*ZZ*BIGBOXDEMO     ", "*ZZ*SOMEONE ELSE    "));

        result.Errors.Select(error => error.Code).ShouldBe(["ISA06"]);
        result.Status.ShouldBe(ValidationStatus.Rejected);
    }

    [Fact]
    public void A_receiver_that_is_not_us_is_rejected_with_ISA08()
    {
        EnvelopeValidation result = Validate(Edit("*ZZ*NWDEMOSUPPLY   ", "*ZZ*SOMEONE ELSE    "));

        result.Errors.Select(error => error.Code).ShouldBe(["ISA08"]);
    }

    [Fact]
    public void A_transaction_set_that_is_not_an_850_is_code_1()
    {
        EnvelopeValidation result = Validate(Edit("ST*850*", "ST*810*").Replace("SE*13*", "SE*13*", StringComparison.Ordinal));

        result.Sets.Single().Codes.ShouldBe(["1"]);
        result.Status.ShouldBe(ValidationStatus.Rejected);
    }

    [Fact]
    public void A_missing_required_segment_rejects_the_set_with_code_5_and_an_AK3_note_for_a_mandatory_segment()
    {
        EnvelopeValidation result = Validate(Edit("CTT*2~\n", string.Empty).Replace("SE*13*", "SE*12*", StringComparison.Ordinal));

        TransactionSetValidation set = result.Sets.Single();
        result.Status.ShouldBe(ValidationStatus.Rejected);
        set.Codes.ShouldBe(["5"]);
        set.Notes.ShouldBe([new SegmentNote("CTT", 12, "3", "Mandatory segment CTT is missing.")]);
    }

    [Fact]
    public void An_unknown_segment_is_accepted_with_errors_and_noted()
    {
        EnvelopeValidation result = Validate(Edit("REF*DP*042~\n", "REF*DP*042~\nXYZ*1~\n").Replace("SE*13*", "SE*14*", StringComparison.Ordinal));

        result.Status.ShouldBe(ValidationStatus.AcceptedWithErrors);
        TransactionSetValidation set = result.Sets.Single();
        set.Status.ShouldBe(ValidationStatus.AcceptedWithErrors);
        set.Codes.ShouldBe(["5"]);
        set.Notes.Single().ShouldBe(new SegmentNote("XYZ", 4, "1", "Segment XYZ is not part of the purchase order layout."));
        result.Groups.Single().Code.ShouldBe("E");
    }

    [Fact]
    public void A_group_with_one_accepted_and_one_rejected_set_is_partially_accepted()
    {
        string text = Edit("SE*13*0001~\n", "SE*13*0001~\nST*810*0002~\nSE*2*0002~\n").Replace("GE*1*101", "GE*2*101", StringComparison.Ordinal);

        EnvelopeValidation result = Validate(text);

        result.Groups.Single().Code.ShouldBe("P");
        result.Groups.Single().Accepted.ShouldBe(1);
        result.Status.ShouldBe(ValidationStatus.AcceptedWithErrors);
    }

    [Fact]
    public void Segments_that_do_not_start_with_an_ISA_are_rejected_with_a_reader_error()
    {
        EnvelopeValidation result = EnvelopeValidator.Validate(FixtureSegments.Split("GS*PO*X~"), TestPartner.Profile);

        result.Status.ShouldBe(ValidationStatus.Rejected);
        result.Interchange.ShouldBeNull();
        result.Errors.Single().Code.ShouldBe("READER");
    }

    [Fact]
    public void An_interchange_without_a_group_is_rejected()
    {
        EnvelopeValidation result = Validate(string.Join("\n", Clean.Split('\n')[0], "IEA*0*000000101~"));

        result.Status.ShouldBe(ValidationStatus.Rejected);
        result.Groups.ShouldBeEmpty();
        result.Errors.ShouldContain(error => error.Code == "IEA01");
    }

    [Theory]
    [InlineData(ValidationStatus.Accepted, "A", "accepted")]
    [InlineData(ValidationStatus.AcceptedWithErrors, "E", "accepted-with-errors")]
    [InlineData(ValidationStatus.Rejected, "R", "rejected")]
    public void Statuses_have_an_X12_code_and_a_contract_spelling(ValidationStatus status, string code, string wire)
    {
        (status.ToCode(), status.ToWire()).ShouldBe((code, wire));
    }
}
