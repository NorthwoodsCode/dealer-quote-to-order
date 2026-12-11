using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Tests.X12;

public sealed class X12WriterTests
{
    [Fact]
    public void Segment_joins_the_id_and_elements_with_the_given_delimiters()
    {
        X12Writer writer = new(new Delimiters('|', '^', '\''));

        writer.Segment(new SegmentSpec("PO1", "1", "24", "EA")).ShouldBe("PO1|1|24|EA'");
    }

    [Fact]
    public void Segment_keeps_empty_and_trailing_empty_elements_exactly_as_given()
    {
        X12Writer writer = new(Delimiters.Default);

        writer.Segment(new SegmentSpec("N1", "ST", string.Empty, "92", string.Empty)).ShouldBe("N1*ST**92*~");
    }

    [Fact]
    public void Segment_replaces_delimiters_and_line_breaks_inside_values_with_a_space()
    {
        X12Writer writer = new(Delimiters.Default);

        writer.Segment(new SegmentSpec("REF", "ZZ", "a*b>c~d\ne")).ShouldBe("REF*ZZ*a b c d e~");
    }

    [Fact]
    public void Document_puts_one_segment_per_line_with_a_closing_line_feed()
    {
        X12Writer.Document(["A*1~", "B*2~"]).ShouldBe("A*1~\nB*2~\n");
    }

    [Fact]
    public void Segment_rejects_a_missing_spec()
    {
        Should.Throw<ArgumentNullException>(() => new X12Writer(Delimiters.Default).Segment(null!));
    }
}
