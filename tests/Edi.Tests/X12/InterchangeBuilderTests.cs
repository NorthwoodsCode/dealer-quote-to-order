using DealerQuoteToOrder.Edi.Tests.Support;
using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Tests.X12;

public sealed class InterchangeBuilderTests
{
    private static readonly SegmentSpec[] Body = [new("BAK", "00", "AD", "PO1"), new("CTT", "0")];

    [Fact]
    public void ToPartner_wraps_the_body_with_our_ids_as_sender_and_counts_the_segments()
    {
        string text = InterchangeBuilder.ToPartner(TestPartner.Profile).Build("PR", "855", Body, new ControlNumbers(12, 34, 56), TestPartner.Clock);

        text.ShouldBe(string.Concat(
            "ISA*00*          *00*          *ZZ*NWDEMOSUPPLY   *ZZ*BIGBOXDEMO     *261210*0930*U*00401*000000012*0*T*>~\n",
            "GS*PR*NWDEMOSUPPLY*BIGBOXDEMO*20261210*0930*0034*X*004010~\n",
            "ST*855*0056~\n",
            "BAK*00*AD*PO1~\n",
            "CTT*0~\n",
            "SE*4*0056~\n",
            "GE*1*0034~\n",
            "IEA*1*000000012~\n"));
    }

    [Fact]
    public void The_ISA_is_exactly_106_characters_and_declares_the_profile_delimiters()
    {
        string text = InterchangeBuilder.ToPartner(TestPartner.Profile).Build("PR", "855", Body, ControlNumbers.First, TestPartner.Clock);

        string isa = text[..text.IndexOf('\n')];
        isa.Length.ShouldBe(SegmentReader.IsaLength);
        SegmentReader.ReadDelimiters(isa).ShouldBe(TestPartner.Profile.Delimiters);
    }

    [Fact]
    public void FromPartner_puts_the_partner_first_and_uses_the_delimiters_it_is_given()
    {
        string text = InterchangeBuilder.FromPartner(TestPartner.Profile, new Delimiters('|', '^', '\'')).Build("PO", "850", Body, ControlNumbers.First, TestPartner.Clock);

        text.ShouldStartWith("ISA|00|          |00|          |ZZ|BIGBOXDEMO     |ZZ|NWDEMOSUPPLY   |261210|0930|U|00401|000000001|0|T|^'\n");
        text.ShouldContain("GS|PO|BIGBOXDEMO|NWDEMOSUPPLY|20261210|0930|0001|X|004010'\n");
        SegmentReader.ReadDelimiters(text).ShouldBe(new Delimiters('|', '^', '\''));
    }

    [Fact]
    public void Control_numbers_are_padded_and_grow_past_their_minimum_width()
    {
        ControlNumbers numbers = new(123456789, 12345, 7);

        (numbers.InterchangeText, numbers.GroupText, numbers.TransactionText).ShouldBe(("123456789", "12345", "0007"));
    }

    [Fact]
    public void The_time_is_stamped_in_UTC_from_the_given_moment()
    {
        DateTimeOffset local = new(2026, 12, 10, 4, 30, 0, TimeSpan.FromHours(-5));

        string text = InterchangeBuilder.ToPartner(TestPartner.Profile).Build("FA", "997", Body, ControlNumbers.First, local);

        text.ShouldContain("*261210*0930*U*");
    }

    [Fact]
    public void A_missing_body_is_rejected()
    {
        Should.Throw<ArgumentNullException>(() => InterchangeBuilder.ToPartner(TestPartner.Profile).Build("FA", "997", null!, ControlNumbers.First, TestPartner.Clock));
    }
}
