using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Tests.X12;

/// <summary>The delimiter reader also enforces the fixed width of the ISA, so a misaligned header is refused instead of misread.</summary>
public sealed class IsaWidthTests
{
    private const string Isa = "ISA*00*          *00*          *ZZ*BIGBOXDEMO     *ZZ*NWDEMOSUPPLY   *261210*0930*U*00401*000000101*0*T*>~";

    [Fact]
    public void The_sample_ISA_is_106_characters_and_reads_the_default_delimiters()
    {
        Isa.Length.ShouldBe(SegmentReader.IsaLength);
        SegmentReader.ReadDelimiters(Isa).ShouldBe(Delimiters.Default);
    }

    [Fact]
    public void An_ISA_whose_control_number_has_eight_digits_is_not_106_wide_and_is_refused()
    {
        string shortIsa = Isa.Replace("*000000101*", "*00000101*", StringComparison.Ordinal) + "\nGS*PO~";

        EdiFormatException exception = Should.Throw<EdiFormatException>(() => SegmentReader.ReadDelimiters(shortIsa));

        exception.Message.ShouldContain("fixed width");
    }

    [Fact]
    public void An_ISA13_with_a_letter_in_it_is_refused()
    {
        string bad = Isa.Replace("*000000101*", "*0000A0101*", StringComparison.Ordinal);

        Should.Throw<EdiFormatException>(() => SegmentReader.ReadDelimiters(bad)).Message.ShouldContain("ISA13");
    }

    [Fact]
    public void A_well_formed_ISA_with_other_delimiters_passes_the_width_check()
    {
        string other = Isa.Replace('*', '|').Replace('>', '^').Replace('~', '\'');

        SegmentReader.ReadDelimiters(other).ShouldBe(new Delimiters('|', '^', '\''));
    }
}
