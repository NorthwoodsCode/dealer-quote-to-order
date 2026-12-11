using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Tests.X12;

/// <summary>Pins the rules of <see cref="SegmentReader"/>. The <c>Split</c> tests fail until the hand-written core loop exists.</summary>
[Trait("DependsOn", "HandWritten")]
public sealed class SegmentReaderTests
{
    private const string Isa = "ISA*00*          *00*          *ZZ*BIGBOXDEMO     *ZZ*NWDEMOSUPPLY   *261210*0930*U*00401*000000101*0*T*>~";

    private static readonly string Interchange = string.Join(
        "\n",
        Isa,
        "GS*PO*BIGBOXDEMO*NWDEMOSUPPLY*20261210*0930*101*X*004010~",
        "ST*850*0001~",
        "BEG*00*NE*4500012345**20261210~",
        "REF*DP*042~",
        "DTM*002*20261217~",
        "N1*ST*BIGBOX DC 07*92*0007~",
        "N3*100 DEMO PARKWAY~",
        "N4*SPRINGFIELD*IL*62701*US~",
        "PO1*1*24*EA*41.50**BP*BB-778812*VP*TRIMBD-1X4-PN~",
        "PID*F****TRIM BOARD 1X4 PINE~",
        "PO1*2*10*CT*96.00**BP*BB-100233*VP*CAULK-WHITE~",
        "PID*F****CAULK WHITE CARTON OF 12~",
        "CTT*2~",
        "SE*13*0001~",
        "GE*1*101~",
        "IEA*1*000000101~",
        string.Empty);

    [Fact]
    public void ReadDelimiters_takes_the_three_characters_from_their_fixed_ISA_positions()
    {
        Delimiters delimiters = SegmentReader.ReadDelimiters(Isa);

        delimiters.ShouldBe(new Delimiters('*', '>', '~'));
    }

    [Fact]
    public void ReadDelimiters_accepts_non_default_characters()
    {
        string isa = Isa.Replace('*', '|').Replace('>', '^').Replace('~', '\'');

        SegmentReader.ReadDelimiters(isa).ShouldBe(new Delimiters('|', '^', '\''));
    }

    [Theory]
    [InlineData("GS*PO*X~")]
    [InlineData("")]
    [InlineData("ISA*00*  short~")]
    public void ReadDelimiters_rejects_text_without_a_whole_ISA(string text)
    {
        Should.Throw<EdiFormatException>(() => SegmentReader.ReadDelimiters(text));
    }

    [Fact]
    public void ReadDelimiters_rejects_delimiters_that_are_not_distinct()
    {
        string isa = Isa.Replace('>', '*');

        Should.Throw<EdiFormatException>(() => SegmentReader.ReadDelimiters(isa)).Message.ShouldContain("distinct");
    }

    [Fact]
    public void Split_separates_segments_and_elements_and_takes_the_first_element_as_the_id()
    {
        IReadOnlyList<Segment> segments = SegmentReader.Split("ST*850*0001~BEG*00*NE*4500012345**20261210~", Delimiters.Default);

        segments.Count.ShouldBe(2);
        segments[0].Id.ShouldBe("ST");
        segments[0].Elements.ShouldBe(["850", "0001"]);
        segments[1].Id.ShouldBe("BEG");
        segments[1].Elements.ShouldBe(["00", "NE", "4500012345", "", "20261210"]);
    }

    [Fact]
    public void Split_keeps_empty_elements_so_X12_positions_stay_stable()
    {
        Segment pid = SegmentReader.Split("PID*F****TRIM BOARD 1X4 PINE~", Delimiters.Default).Single();

        pid.Element(1).ShouldBe("F");
        pid.Element(2).ShouldBe(string.Empty);
        pid.Element(4).ShouldBe(string.Empty);
        pid.Element(5).ShouldBe("TRIM BOARD 1X4 PINE");
        pid.Element(6).ShouldBe(string.Empty, "an element past the end reads as empty");
    }

    [Fact]
    public void Split_keeps_trailing_empty_elements_as_written()
    {
        Segment segment = SegmentReader.Split("REF*DP*042**~", Delimiters.Default).Single();

        segment.Elements.ShouldBe(["DP", "042", "", ""]);
    }

    [Fact]
    public void Split_does_not_trim_element_content()
    {
        Segment segment = SegmentReader.Split("REF*DP* 042 ~", Delimiters.Default).Single();

        segment.Element(2).ShouldBe(" 042 ");
    }

    [Fact]
    public void Split_leaves_component_separators_inside_the_element()
    {
        Segment segment = SegmentReader.Split("N1*ST*A>B~", Delimiters.Default).Single();

        segment.Element(2).ShouldBe("A>B");
        segment.Components(2, Delimiters.Default).ShouldBe(["A", "B"]);
    }

    [Theory]
    [InlineData("ST*850*0001~\r\nBEG*00~\r\n")]
    [InlineData("ST*850*0001~\nBEG*00~\n")]
    [InlineData("ST*850*0001~\n\n  BEG*00~")]
    [InlineData("ST*850*0001~\tBEG*00~ ")]
    public void Split_skips_line_breaks_and_whitespace_after_a_terminator(string text)
    {
        IReadOnlyList<Segment> segments = SegmentReader.Split(text, Delimiters.Default);

        segments.Select(segment => segment.Id).ShouldBe(["ST", "BEG"]);
        segments[1].Elements.ShouldBe(["00"]);
    }

    [Fact]
    public void Split_uses_the_delimiters_it_is_given()
    {
        Delimiters delimiters = new('|', '^', '\'');

        IReadOnlyList<Segment> segments = SegmentReader.Split("ST|850|0001'BEG|00|NE'N1|ST|A^B'", delimiters);

        segments.Select(segment => segment.Id).ShouldBe(["ST", "BEG", "N1"]);
        segments[1].Elements.ShouldBe(["00", "NE"]);
        segments[2].Components(2, delimiters).ShouldBe(["A", "B"]);
        segments[2].Element(2).ShouldBe("A^B", "the default separators mean nothing here");
    }

    [Fact]
    public void Split_numbers_segments_from_one_in_order()
    {
        IReadOnlyList<Segment> segments = SegmentReader.Split("ST*850*0001~BEG*00~CTT*0~SE*4*0001~", Delimiters.Default);

        segments.Select(segment => segment.Position).ShouldBe([1, 2, 3, 4]);
    }

    [Fact]
    public void Split_rejects_text_after_the_last_terminator_that_is_not_whitespace()
    {
        Should.Throw<EdiFormatException>(() => SegmentReader.Split("ST*850*0001~BEG*00", Delimiters.Default))
            .Message.ShouldContain("terminator");
    }

    [Theory]
    [InlineData("ST*850*0001~~")]
    [InlineData("~ST*850*0001~")]
    public void Split_rejects_an_empty_segment(string text)
    {
        Should.Throw<EdiFormatException>(() => SegmentReader.Split(text, Delimiters.Default));
    }

    [Fact]
    public void Split_of_empty_or_whitespace_text_gives_no_segments()
    {
        SegmentReader.Split(string.Empty, Delimiters.Default).ShouldBeEmpty();
        SegmentReader.Split("\n", Delimiters.Default).ShouldBeEmpty();
    }

    [Fact]
    public void Read_takes_the_delimiters_from_the_ISA_and_reads_a_whole_interchange()
    {
        IReadOnlyList<Segment> segments = SegmentReader.Read(Interchange);

        segments.Count.ShouldBe(17);
        segments[0].Id.ShouldBe("ISA");
        segments[0].Element(13).ShouldBe("000000101");
        segments[0].Element(16).ShouldBe(">");
        segments[0].Element(6).ShouldBe("BIGBOXDEMO     ", "ISA ids keep their padding");
        segments[^1].Id.ShouldBe("IEA");
        segments.Single(segment => segment.Id == "SE").Element(1).ShouldBe("13");
        segments.Count(segment => segment.Id == "PO1").ShouldBe(2);
    }

    [Fact]
    public void Read_reads_the_same_interchange_written_with_other_delimiters()
    {
        string other = Interchange.Replace('*', '|').Replace('>', '^').Replace('~', '\'');

        IReadOnlyList<Segment> segments = SegmentReader.Read(other);

        segments.Count.ShouldBe(17);
        segments.Single(segment => segment.Id == "BEG").Element(3).ShouldBe("4500012345");
        segments.Single(segment => segment.Id == "N4").Elements.ShouldBe(["SPRINGFIELD", "IL", "62701", "US"]);
    }
}
