using DealerQuoteToOrder.Edi.Documents;
using DealerQuoteToOrder.Edi.Tests.Support;
using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Tests.Documents;

public sealed class Writer856And810Tests
{
    [Fact]
    public void The_856_matches_the_committed_golden_file()
    {
        string text = ShipNotice856Writer.Write(TestShipment.Notice, TestPartner.Profile, ControlNumbers.First, TestPartner.Clock);

        text.ShouldBe(TestPartner.Golden("shipped.856.edi"));
    }

    [Fact]
    public void The_856_nests_shipment_order_pack_and_item_levels_and_counts_the_HL_segments()
    {
        string text = ShipNotice856Writer.Write(TestShipment.Notice, TestPartner.Profile, ControlNumbers.First, TestPartner.Clock);

        IReadOnlyList<DealerQuoteToOrder.Edi.X12.Segment> segments = FixtureSegments.Split(text);
        segments.Where(segment => segment.Id == "HL").Select(segment => string.Join('/', segment.Elements)).ShouldBe(["1//S", "2/1/O", "3/2/P", "4/3/I", "5/2/P", "6/5/I"]);
        segments.Single(segment => segment.Id == "CTT").Element(1).ShouldBe("6");
    }

    [Fact]
    public void The_856_spreads_lines_over_packs_round_robin_and_sums_the_pack_weights()
    {
        ShipmentNotice notice = TestShipment.Notice with
        {
            Ssccs = ["000000000000000001", "000000000000000002"],
            Lines = [.. Enumerable.Range(1, 3).Select(index => new ShipmentLine($"BP{index}", $"P{index}", index, "EA"))],
        };

        string text = ShipNotice856Writer.Write(notice, TestPartner.Profile, ControlNumbers.First, TestPartner.Clock);

        text.ShouldContain("TD1*CTN25*2***G*50.0*LB~\n");
        text.ShouldContain("MAN*GM*000000000000000001~\nHL*4*3*I~\nLIN**BP*BP1*VP*P1~\nSN1**1*EA~\nHL*5*3*I~\nLIN**BP*BP3*VP*P3~\nSN1**3*EA~\nHL*6*2*P~\nMAN*GM*000000000000000002~\nHL*7*6*I~\nLIN**BP*BP2*VP*P2~\nSN1**2*EA~\n");
        text.ShouldContain("CTT*7~\n");
    }

    [Fact]
    public void The_856_needs_at_least_one_pack()
    {
        Should.Throw<ArgumentException>(() => ShipNotice856Writer.Write(TestShipment.Notice with { Ssccs = [] }, TestPartner.Profile, ControlNumbers.First, TestPartner.Clock));
    }

    [Fact]
    public void The_810_matches_the_committed_golden_file()
    {
        string text = Invoice810Writer.Write(TestShipment.Invoice, TestPartner.Profile, ControlNumbers.First, TestPartner.Clock);

        text.ShouldBe(TestPartner.Golden("shipped.810.edi"));
    }

    [Fact]
    public void The_810_total_is_in_cents_and_the_terms_come_from_the_profile()
    {
        InvoiceDocument invoice = TestShipment.Invoice with { Amount = 1234.565m };

        string text = Invoice810Writer.Write(invoice, TestPartner.Profile, ControlNumbers.First, TestPartner.Clock);

        text.ShouldContain("TDS*123457~\n");
        text.ShouldContain("ITD*01*3*2.00**10**30~\n");
    }
}
