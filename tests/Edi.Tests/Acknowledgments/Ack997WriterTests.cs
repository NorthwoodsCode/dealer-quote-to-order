using DealerQuoteToOrder.Edi.Acknowledgments;
using DealerQuoteToOrder.Edi.Envelope;
using DealerQuoteToOrder.Edi.Tests.Support;
using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Tests.Acknowledgments;

public sealed class Ack997WriterTests
{
    private const string Isa = "ISA*00*          *00*          *ZZ*NWDEMOSUPPLY   *ZZ*BIGBOXDEMO     *261210*0930*U*00401*000000001*0*T*>~\n";
    private const string Gs = "GS*FA*NWDEMOSUPPLY*BIGBOXDEMO*20261210*0930*0001*X*004010~\n";

    private static string Write(string interchange)
    {
        EnvelopeValidation validation = EnvelopeValidator.Validate(FixtureSegments.Split(interchange), TestPartner.Profile);
        return Ack997Writer.Write(validation, TestPartner.Profile, ControlNumbers.First, TestPartner.Clock);
    }

    private static string Clean => TestPartner.Fixture("clean");

    [Fact]
    public void An_accepted_850_gets_AK1_AK2_AK5_A_and_AK9_A()
    {
        Write(Clean).ShouldBe(Isa + Gs + "ST*997*0001~\nAK1*PO*101~\nAK2*850*0001~\nAK5*A~\nAK9*A*1*1*1~\nSE*6*0001~\nGE*1*0001~\nIEA*1*000000001~\n");
    }

    [Fact]
    public void A_wrong_SE_count_is_AK5_R_with_code_4_and_AK9_R_accepting_none()
    {
        string text = Write(Clean.Replace("SE*13*", "SE*14*", StringComparison.Ordinal));

        text.ShouldContain("AK5*R*4~\nAK9*R*1*1*0~\n");
    }

    [Fact]
    public void A_missing_required_segment_writes_an_AK3_note_before_the_AK5()
    {
        string text = Write(Clean.Replace("CTT*2~\n", string.Empty, StringComparison.Ordinal).Replace("SE*13*", "SE*12*", StringComparison.Ordinal));

        text.ShouldContain("AK2*850*0001~\nAK3*CTT*12**3~\nAK5*R*5~\nAK9*R*1*1*0~\n");
    }

    [Fact]
    public void An_unknown_segment_is_accepted_with_errors_and_noted()
    {
        string text = Write(Clean.Replace("REF*DP*042~\n", "REF*DP*042~\nXYZ*1~\n", StringComparison.Ordinal).Replace("SE*13*", "SE*14*", StringComparison.Ordinal));

        text.ShouldContain("AK3*XYZ*4**1~\nAK5*E*5~\nAK9*E*1*1*1~\n");
    }

    [Fact]
    public void An_interchange_error_reports_AK905_6_on_the_group()
    {
        string text = Write(Clean.Replace("IEA*1*000000101", "IEA*1*000000999", StringComparison.Ordinal));

        text.ShouldContain("AK5*R~\nAK9*R*1*1*0*6~\n");
    }

    [Fact]
    public void A_group_error_reports_its_AK905_code()
    {
        string text = Write(Clean.Replace("GE*1*101", "GE*1*999", StringComparison.Ordinal));

        text.ShouldContain("AK9*R*1*1*0*4~\n");
    }

    [Fact]
    public void A_partially_accepted_group_is_AK9_P()
    {
        string text = Write(Clean.Replace("SE*13*0001~\n", "SE*13*0001~\nST*810*0002~\nSE*2*0002~\n", StringComparison.Ordinal).Replace("GE*1*101", "GE*2*101", StringComparison.Ordinal));

        text.ShouldContain("AK2*850*0001~\nAK5*A~\nAK2*810*0002~\nAK5*R*1~\nAK9*P*2*2*1~\n");
    }

    [Fact]
    public void An_interchange_with_no_group_still_gets_a_rejecting_997()
    {
        string text = Write("ISA*00*          *00*          *ZZ*BIGBOXDEMO     *ZZ*NWDEMOSUPPLY   *261210*0930*U*00401*000000101*0*T*>~\nIEA*0*000000101~\n");

        text.ShouldContain("AK1*PO*0~\nAK9*R*0*0*0*6~\n");
    }

    [Fact]
    public void The_997_is_addressed_with_the_profile_delimiters()
    {
        string text = Ack997Writer.Write(
            EnvelopeValidator.Validate(FixtureSegments.Split(Clean), TestPartner.Profile),
            TestPartner.Profile with { Delimiters = new Delimiters('|', '^', '\'') },
            ControlNumbers.First,
            TestPartner.Clock);

        text.ShouldStartWith("ISA|00|");
        text.ShouldContain("AK9|A|1|1|1'\n");
    }

}
