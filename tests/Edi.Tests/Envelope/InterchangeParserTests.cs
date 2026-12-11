using DealerQuoteToOrder.Edi.Envelope;
using DealerQuoteToOrder.Edi.Tests.Support;

namespace DealerQuoteToOrder.Edi.Tests.Envelope;

public sealed class InterchangeParserTests
{
    [Fact]
    public void A_clean_interchange_has_one_group_with_one_set_holding_ST_to_SE()
    {
        Interchange interchange = InterchangeParser.Parse(FixtureSegments.Split(TestPartner.Fixture("clean")))!;

        FunctionalGroup group = interchange.Groups.Single();
        TransactionSet set = group.Sets.Single();
        (interchange.ControlNumber, group.FunctionalId, group.ControlNumber, group.Version).ShouldBe(("000000101", "PO", "101", "004010"));
        (set.Id, set.ControlNumber, set.Segments.Count).ShouldBe(("850", "0001", 13));
        set.Segments[0].Id.ShouldBe("ST");
        set.Segments[^1].Id.ShouldBe("SE");
        interchange.Trailer.ShouldNotBeNull();
    }

    [Fact]
    public void A_set_without_SE_is_closed_by_the_next_trailer_and_has_no_trailer()
    {
        Interchange interchange = InterchangeParser.Parse(FixtureSegments.Split("ISA*1~GS*PO~ST*850*1~BEG*00~GE*1*1~IEA*1*1~"))!;

        TransactionSet set = interchange.Groups.Single().Sets.Single();
        set.Trailer.ShouldBeNull();
        set.Segments.Select(segment => segment.Id).ShouldBe(["ST", "BEG"]);
    }

    [Fact]
    public void A_second_ST_closes_the_open_set_and_a_second_GS_closes_the_open_group()
    {
        Interchange interchange = InterchangeParser.Parse(FixtureSegments.Split("ISA*1~GS*PO~ST*850*1~ST*850*2~SE*2*2~GS*PO~ST*850*3~SE*2*3~GE*1*1~"))!;

        interchange.Groups.Count.ShouldBe(2);
        interchange.Groups[0].Sets.Count.ShouldBe(2);
        interchange.Groups[0].Trailer.ShouldBeNull();
        interchange.Groups[1].Trailer.ShouldNotBeNull();
        interchange.Trailer.ShouldBeNull();
    }

    [Fact]
    public void An_empty_list_or_one_without_an_ISA_gives_no_interchange()
    {
        InterchangeParser.Parse([]).ShouldBeNull();
        InterchangeParser.Parse(FixtureSegments.Split("GS*PO~")).ShouldBeNull();
    }
}
