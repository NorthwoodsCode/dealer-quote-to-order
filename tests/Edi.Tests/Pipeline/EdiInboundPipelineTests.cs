using DealerQuoteToOrder.Edi.Envelope;
using DealerQuoteToOrder.Edi.Mapping;
using DealerQuoteToOrder.Edi.Partners;
using DealerQuoteToOrder.Edi.Pipeline;
using DealerQuoteToOrder.Edi.Tests.Support;
using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Tests.Pipeline;

public sealed class EdiInboundPipelineTests
{
    private static InboundResult Run(string text, PartnerProfile? profile = null) =>
        EdiInboundPipeline.RunSegments(
            FixtureSegments.Split(text),
            profile ?? TestPartner.Profile,
            TestPartner.Items,
            TestPartner.Prices,
            TestPartner.ShipTos,
            TestPartner.DefaultShipTo,
            ControlNumbers.First,
            TestPartner.Clock);

    [Fact]
    public void A_clean_order_has_every_part_of_the_result()
    {
        InboundResult result = Run(TestPartner.Fixture("clean"));

        result.PartnerId.ShouldBe("BIGBOX");
        result.Segments.Count.ShouldBe(17);
        result.Envelope!.Status.ShouldBe(ValidationStatus.Accepted);
        result.Document!.PoNumber.ShouldBe("4500012345");
        result.Mapping!.AcknowledgmentType.ShouldBe("AD");
        new AckFacts(result.Ack997!).Ak9Status.ShouldBe("A");
        new AckFacts(result.Ack855!).LineCodes.ShouldBe(["IA", "IA"]);
        result.ReaderError.ShouldBeNull();
    }

    [Fact]
    public void The_unit_fixture_acknowledges_a_clean_line_a_converted_line_and_an_unsold_unit()
    {
        InboundResult result = Run(TestPartner.Fixture("uom-mismatch"));

        result.Segments.Count.ShouldBe(19);
        result.Mapping!.AcknowledgmentType.ShouldBe("AC");
        result.Mapping.Lines.Select(line => (line.Status, line.Uom, line.Qty)).ShouldBe([(LineStatus.Accepted, "EA", 24), (LineStatus.QuantityChanged, "EA", 18), (LineStatus.Rejected, null, 4)]);
        result.Mapping.Variances.ShouldBeEmpty();
        result.Mapping.OrderLines.Count().ShouldBe(2);
        AckFacts facts = new(result.Ack855!);
        facts.Bak02.ShouldBe("AC");
        facts.LineCodes.ShouldBe(["IA", "IQ", "IR"]);
    }

    [Fact]
    public void A_rejected_envelope_has_a_997_but_no_document_mapping_or_855()
    {
        InboundResult result = Run(TestPartner.Fixture("malformed-envelope"));

        (result.Document, result.Mapping, result.Ack855).ShouldBe((null, null, null));
        new AckFacts(result.Ack997!).Ak502Codes.ShouldBe(["4"]);
        result.Envelope!.Status.ShouldBe(ValidationStatus.Rejected);
    }

    [Fact]
    public void The_hold_action_maps_the_order_but_writes_no_855()
    {
        InboundResult result = Run(TestPartner.Fixture("price-variance"), TestPartner.WithAction(VarianceActions.Hold));

        result.Mapping!.Hold.ShouldBeTrue();
        result.Ack855.ShouldBeNull();
        result.Ack997.ShouldNotBeNull();
    }

    [Fact]
    public void An_unknown_ship_to_gets_an_855_that_rejects_every_line()
    {
        InboundResult result = Run(TestPartner.Fixture("clean").Replace("*92*0007~", "*92*9999~", StringComparison.Ordinal));

        result.Mapping!.ShipToError.ShouldNotBeNull();
        AckFacts facts = new(result.Ack855!);
        facts.Bak02.ShouldBe("RJ");
        facts.LineCodes.ShouldBe(["IR", "IR"]);
    }

    [Fact]
    public void An_unknown_segment_is_accepted_with_errors_and_the_order_is_still_mapped()
    {
        InboundResult result = Run(TestPartner.Fixture("clean").Replace("REF*DP*042~\n", "REF*DP*042~\nXYZ*1~\n", StringComparison.Ordinal).Replace("SE*13*", "SE*14*", StringComparison.Ordinal));

        result.Envelope!.Status.ShouldBe(ValidationStatus.AcceptedWithErrors);
        result.Mapping.ShouldNotBeNull();
        new AckFacts(result.Ack997!).Ak9Status.ShouldBe("E");
        result.Ack855.ShouldNotBeNull();
    }

    [Fact]
    public void Text_without_an_ISA_has_a_reader_error_and_no_acknowledgments()
    {
        InboundResult result = EdiInboundPipeline.Run("this is not X12", TestPartner.Profile, TestPartner.Items, TestPartner.Prices, TestPartner.ShipTos, TestPartner.DefaultShipTo, ControlNumbers.First, TestPartner.Clock);

        result.ReaderError.ShouldBe("The text does not start with an ISA segment. (at offset 0)");
        (result.Segments, result.Envelope, result.Ack997, result.Ack855, result.PartnerId).ShouldBe(([], null, null, null, "BIGBOX"));
    }

    [Fact]
    public void Inspecting_text_without_an_ISA_reports_the_reader_error()
    {
        InboundResult result = EdiInboundPipeline.Inspect("ISA*short~");

        result.ReaderError.ShouldNotBeNull();
        result.Envelope.ShouldBeNull();
    }

    [Fact]
    [Trait("DependsOn", "HandWritten")]
    public void Run_reads_the_text_through_the_segment_reader()
    {
        string clean = TestPartner.Fixture("clean");

        InboundResult result = EdiInboundPipeline.Run(clean, TestPartner.Profile, TestPartner.Items, TestPartner.Prices, TestPartner.ShipTos, TestPartner.DefaultShipTo, ControlNumbers.First, TestPartner.Clock);

        result.Mapping!.Lines.Count.ShouldBe(2);
    }

    [Fact]
    [Trait("DependsOn", "HandWritten")]
    public void Run_reads_the_unit_fixture_through_the_segment_reader()
    {
        InboundResult result = EdiInboundPipeline.Run(TestPartner.Fixture("uom-mismatch"), TestPartner.Profile, TestPartner.Items, TestPartner.Prices, TestPartner.ShipTos, TestPartner.DefaultShipTo, ControlNumbers.First, TestPartner.Clock);

        new AckFacts(result.Ack855!).LineCodes.ShouldBe(["IA", "IQ", "IR"]);
    }

    [Fact]
    [Trait("DependsOn", "HandWritten")]
    public void Inspect_reads_segments_the_envelope_and_the_order_without_a_partner()
    {
        InboundResult result = EdiInboundPipeline.Inspect(TestPartner.Fixture("clean"));

        result.Envelope!.Status.ShouldBe(ValidationStatus.Accepted);
        result.Document!.Lines.Count.ShouldBe(2);
        (result.Mapping, result.Ack997, result.PartnerId).ShouldBe((null, null, string.Empty));
    }

    [Fact]
    public void Only_the_first_accepted_850_is_mapped()
    {
        string clean = TestPartner.Fixture("clean");
        string second = clean.Replace("4500012345", "4500099999", StringComparison.Ordinal);
        string stSet = string.Join("\n", second.Split('\n').SkipWhile(line => !line.StartsWith("ST*", StringComparison.Ordinal)).TakeWhile(line => !line.StartsWith("GE*", StringComparison.Ordinal)).Select(line => line.Replace("0001", "0002", StringComparison.Ordinal)));
        string both = clean.Replace("GE*1*101", stSet + "\nGE*2*101", StringComparison.Ordinal);

        InboundResult result = Run(both);

        result.Document!.PoNumber.ShouldBe("4500012345");
        result.Envelope!.Sets.Count().ShouldBe(2);
    }
}
