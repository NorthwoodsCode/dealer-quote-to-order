using DealerQuoteToOrder.Edi.Documents;
using DealerQuoteToOrder.Edi.Envelope;
using DealerQuoteToOrder.Edi.Tests.Support;

namespace DealerQuoteToOrder.Edi.Tests.Documents;

public sealed class PurchaseOrder850ReaderTests
{
    private static TransactionSet SetOf(string text) =>
        InterchangeParser.Parse(FixtureSegments.Split(text))!.Groups.Single().Sets.Single();

    [Fact]
    public void The_header_fields_come_from_BEG_REF_DTM_and_the_ship_to_N1_loop()
    {
        PurchaseOrderReading reading = PurchaseOrder850Reader.Read(SetOf(TestPartner.Fixture("clean")), TestPartner.Profile);

        PurchaseOrder850 order = reading.Order;
        (order.Purpose, order.OrderType, order.PoNumber, order.PoDate).ShouldBe(("00", "NE", "4500012345", "20261210"));
        (order.Department, order.RequestedDeliveryDate).ShouldBe(("042", "20261217"));
        (order.ShipToLocationCode, order.ShipToName).ShouldBe(("0007", "BIGBOX DC 07"));
        order.ShipToAddress.ShouldBe(new PartyAddress("100 DEMO PARKWAY", "SPRINGFIELD", "IL", "62701", "US"));
        order.LineCountDeclared.ShouldBe(2);
        reading.Notes.ShouldBeEmpty();
    }

    [Fact]
    public void Each_PO1_becomes_a_line_with_its_qualified_ids_and_the_PID_description()
    {
        PurchaseOrder850 order = PurchaseOrder850Reader.Read(SetOf(TestPartner.Fixture("clean")), null).Order;

        order.Lines.Count.ShouldBe(2);
        PurchaseOrderLine850 first = order.Lines[0];
        (first.LineNumber, first.Qty, first.Uom, first.UnitPrice).ShouldBe(("1", 24m, "EA", 8.29m));
        first.ProductIds.ShouldBe(new Dictionary<string, string> { ["BP"] = "BB-778812", ["VP"] = "TRIMBD-1X4-PN" });
        first.Description.ShouldBe("TRIM BOARD 1X4 PINE");
        order.Lines[1].Uom.ShouldBe("CA");
        order.Lines[1].Description.ShouldBe("EXTERIOR CAULK WHITE");
    }

    [Fact]
    public void A_number_that_cannot_be_read_becomes_zero_and_a_missing_N1_ST_leaves_the_ship_to_empty()
    {
        string text = "ISA*1~GS*PO~ST*850*1~BEG*00*NE*P1**20261210~PO1*1*many*EA*free~CTT*x~SE*5*1~GE*1*1~IEA*1*1~";

        PurchaseOrder850 order = PurchaseOrder850Reader.Read(SetOf(text), null).Order;

        (order.Lines.Single().Qty, order.Lines.Single().UnitPrice).ShouldBe((0m, 0m));
        order.ShipToLocationCode.ShouldBeNull();
        order.ShipToAddress.ShouldBeNull();
        order.LineCountDeclared.ShouldBeNull();
        order.Lines.Single().ProductIds.ShouldBeEmpty();
    }

    [Fact]
    public void N3_and_N4_under_a_party_other_than_the_ship_to_are_ignored()
    {
        string text = "ISA*1~GS*PO~ST*850*1~BEG*00*NE*P1**20261210~N1*BT*BILLING*92*1~N3*1 BILLING ST~N4*TOWN*MN*55555~SE*7*1~GE*1*1~IEA*1*1~";

        PurchaseOrder850Reader.Read(SetOf(text), null).Order.ShipToAddress.ShouldBeNull();
    }

    [Fact]
    public void Required_segments_from_the_profile_that_are_absent_are_noted_as_mandatory_missing()
    {
        string text = "ISA*1~GS*PO~ST*850*1~BEG*00*NE*P1**20261210~SE*3*1~GE*1*1~IEA*1*1~";

        PurchaseOrderReading reading = PurchaseOrder850Reader.Read(SetOf(text), TestPartner.Profile);

        reading.Notes.Select(note => (note.SegmentId, note.Code, note.Position)).ShouldBe([("PO1", "3", 3), ("CTT", "3", 3)]);
    }

    [Fact]
    public void A_set_without_SE_places_the_missing_segment_note_after_the_last_segment()
    {
        string text = "ISA*1~GS*PO~ST*850*1~BEG*00*NE*P1**20261210~GE*1*1~IEA*1*1~";

        PurchaseOrder850Reader.Read(SetOf(text), TestPartner.Profile).Notes.First().Position.ShouldBe(3);
    }

    [Fact]
    public void An_unknown_segment_is_noted_with_its_position_in_the_set()
    {
        string text = "ISA*1~GS*PO~ST*850*1~BEG*00*NE*P1**20261210~FOB*PP~PO1*1*1*EA*1~CTT*1~SE*6*1~GE*1*1~IEA*1*1~";

        PurchaseOrderReading reading = PurchaseOrder850Reader.Read(SetOf(text), TestPartner.Profile);

        reading.Notes.Single().ShouldBe(new SegmentNote("FOB", 3, "1", "Segment FOB is not part of the purchase order layout."));
    }
}
