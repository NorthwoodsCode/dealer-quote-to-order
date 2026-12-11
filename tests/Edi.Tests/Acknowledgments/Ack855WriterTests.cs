using DealerQuoteToOrder.Edi.Acknowledgments;
using DealerQuoteToOrder.Edi.Documents;
using DealerQuoteToOrder.Edi.Mapping;
using DealerQuoteToOrder.Edi.Pipeline;
using DealerQuoteToOrder.Edi.Tests.Support;
using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Tests.Acknowledgments;

public sealed class Ack855WriterTests
{
    private const string Header = "ISA*00*          *00*          *ZZ*NWDEMOSUPPLY   *ZZ*BIGBOXDEMO     *261210*0930*U*00401*000000001*0*T*>~\nGS*PR*NWDEMOSUPPLY*BIGBOXDEMO*20261210*0930*0001*X*004010~\nST*855*0001~\n";
    private const string Footer = "GE*1*0001~\nIEA*1*000000001~\n";

    private static (PurchaseOrder850 Order, MappedPurchaseOrder Mapping) Prepare(string fixture)
    {
        InboundResult result = EdiInboundPipeline.RunSegments(
            FixtureSegments.Split(TestPartner.Fixture(fixture)),
            TestPartner.Profile,
            TestPartner.Items,
            TestPartner.Prices,
            TestPartner.ShipTos,
            TestPartner.DefaultShipTo,
            ControlNumbers.First,
            TestPartner.Clock);
        return (result.Document!, result.Mapping!);
    }

    [Fact]
    public void Every_line_is_accepted_the_855_is_AD_with_IA_for_each_PO1_and_the_order_number_in_BAK08()
    {
        (PurchaseOrder850 order, MappedPurchaseOrder mapping) = Prepare("clean");

        string text = Ack855Writer.Write(order, mapping, "W-000001", TestPartner.Profile, ControlNumbers.First, TestPartner.Clock);

        text.ShouldBe(
            Header
            + "BAK*00*AD*4500012345*20261210****W-000001~\n"
            + "PO1*1*24*EA*8.29**BP*BB-778812*VP*TRIMBD-1X4-PN~\nACK*IA*24*EA~\n"
            + "PO1*2*10*CT*56.04**BP*BB-100233*VP*CAULK-WHITE~\nACK*IA*10*CT~\n"
            + "CTT*2~\nSE*8*0001~\n" + Footer);
    }

    [Fact]
    public void A_rejected_line_echoes_the_partner_values_and_adds_a_REF_ZZ_reason()
    {
        (PurchaseOrder850 order, MappedPurchaseOrder mapping) = Prepare("unknown-item");

        string text = Ack855Writer.Write(order, mapping, null, TestPartner.Profile, ControlNumbers.First, TestPartner.Clock);

        text.ShouldContain("BAK*00*AC*4500012346*20261210~\n");
        text.ShouldContain("PO1*1*12*EA*12.00**BP*BB-999999~\nACK*IR*12*EA~\nREF*ZZ*unknown item~\n");
    }

    [Fact]
    public void A_price_changed_line_carries_our_price_and_IP()
    {
        (PurchaseOrder850 order, MappedPurchaseOrder mapping) = Prepare("price-variance");

        string text = Ack855Writer.Write(order, mapping, null, TestPartner.Profile, ControlNumbers.First, TestPartner.Clock);

        text.ShouldContain("PO1*1*60*EA*14.70**BP*BB-200110*VP*LAP-8-PINE~\nACK*IP*60*EA~\n");
        text.ShouldContain("PO1*2*30*EA*19.80**BP*BB-200160*VP*CORNER-POST-OS~\nACK*IA*30*EA~\n");
    }

    [Fact]
    public void A_converted_line_carries_our_unit_and_quantity_and_IQ()
    {
        (PurchaseOrder850 order, MappedPurchaseOrder mapping) = Prepare("uom-mismatch");

        Ack855Writer.Write(order, mapping, null, TestPartner.Profile, ControlNumbers.First, TestPartner.Clock)
            .ShouldContain("PO1*2*18*EA*39.10**BP*BB-400020*VP*LOCKSET-SATIN~\nACK*IQ*18*EA~\n");
    }

    [Fact]
    public void A_duplicate_is_RJ_with_IR_and_the_reason_on_every_line()
    {
        (PurchaseOrder850 order, _) = Prepare("clean");
        MappedPurchaseOrder rejected = PurchaseOrderMapper.RejectAll(order, TestPartner.Profile, "duplicate PO");

        string text = Ack855Writer.Write(order, rejected, null, TestPartner.Profile, ControlNumbers.First, TestPartner.Clock);

        text.ShouldContain("BAK*00*RJ*4500012345*20261210~\n");
        text.ShouldContain("PO1*1*24*EA*8.29**BP*BB-778812~\nACK*IR*24*EA~\nREF*ZZ*duplicate PO~\n");
        text.ShouldContain("PO1*2*10*CA*56.04**BP*BB-100233~\nACK*IR*10*CA~\nREF*ZZ*duplicate PO~\n");
        text.ShouldContain("CTT*2~\nSE*10*0001~\n");
    }
}
