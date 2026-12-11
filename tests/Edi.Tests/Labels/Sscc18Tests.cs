using DealerQuoteToOrder.Edi.Labels;

namespace DealerQuoteToOrder.Edi.Tests.Labels;

/// <summary>
/// Pins <see cref="Sscc18"/>. The published examples come from GS1's manual check-digit page (GTIN-13) and from public SSCC-18
/// worked examples built on GS1 US's documentation prefix; the sources are listed in docs/PLATFORM_NOTES.md. Every test but the
/// argument checks on <c>Build</c> fails until the hand-written <see cref="Sscc18.CheckDigit"/> exists.
/// </summary>
[Trait("DependsOn", "HandWritten")]
public sealed class Sscc18Tests
{
    [Fact]
    public void CheckDigit_matches_the_GS1_manual_worked_example_for_a_GTIN_13()
    {
        Sscc18.CheckDigit("629104150021").ShouldBe(3);
    }

    [Theory]
    [InlineData("10614141123456789", 7)]
    [InlineData("10614141192837465", 7)]
    public void CheckDigit_matches_published_SSCC_18_examples(string body, int expected)
    {
        Sscc18.CheckDigit(body).ShouldBe(expected);
    }

    [Theory]
    [InlineData("1", 7)]
    [InlineData("10", 9)]
    [InlineData("0", 0)]
    [InlineData("9", 3)]
    [InlineData("0000000000000000", 0)]
    public void CheckDigit_weights_the_rightmost_digit_by_three_and_the_next_by_one(string digits, int expected)
    {
        Sscc18.CheckDigit(digits).ShouldBe(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("12a4")]
    [InlineData("12 4")]
    public void CheckDigit_rejects_empty_input_and_non_digits(string digits)
    {
        Should.Throw<ArgumentException>(() => Sscc18.CheckDigit(digits));
    }

    [Fact]
    public void Build_composes_eighteen_digits_ending_in_the_check_digit()
    {
        string sscc = Sscc18.Build('0', "0999999", 1);

        sscc.Length.ShouldBe(18);
        sscc.ShouldStartWith("00999999000000001");
        sscc[17].ShouldBe((char)('0' + Sscc18.CheckDigit(sscc.AsSpan(0, 17))));
        Sscc18.IsValid(sscc).ShouldBeTrue();
    }

    [Fact]
    public void Build_pads_the_serial_to_fill_the_body_whatever_the_prefix_length()
    {
        Sscc18.Build('1', "061414", 42).ShouldStartWith("10614140000000042");
        Sscc18.Build('1', "061414123456", 42).ShouldStartWith("10614141234560042");
    }

    [Fact]
    public void IsValid_rejects_a_wrong_check_digit_the_wrong_length_and_non_digits()
    {
        string sscc = Sscc18.Build('0', "0999999", 7);
        char wrong = sscc[17] == '0' ? '1' : '0';

        Sscc18.IsValid(sscc[..17] + wrong).ShouldBeFalse();
        Sscc18.IsValid(sscc[..17]).ShouldBeFalse();
        Sscc18.IsValid(sscc[..17] + "x").ShouldBeFalse();
        Sscc18.IsValid(null).ShouldBeFalse();
    }

    [Theory]
    [InlineData('x', "0999999", 1)]
    [InlineData('0', "12345", 1)]
    [InlineData('0', "1234567890123", 1)]
    [InlineData('0', "09999A9", 1)]
    [InlineData('0', "0999999", -1)]
    [InlineData('0', "0999999", 1_000_000_000)]
    public void Build_rejects_parts_that_do_not_fit(char extension, string prefix, long serial)
    {
        Should.Throw<ArgumentException>(() => Sscc18.Build(extension, prefix, serial));
    }
}
