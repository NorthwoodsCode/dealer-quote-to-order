using System.Text.Json;
using DealerQuoteToOrder.Edi.Partners;
using DealerQuoteToOrder.Edi.Pipeline;
using DealerQuoteToOrder.Edi.Playground;
using DealerQuoteToOrder.Edi.Tests.Support;
using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Tests.Playground;

public sealed class PlaygroundResultTests
{
    private static JsonElement Json(string fixture, PartnerProfile? profile = null)
    {
        InboundResult result = EdiInboundPipeline.RunSegments(
            FixtureSegments.Split(TestPartner.Fixture(fixture)),
            profile ?? TestPartner.Profile,
            TestPartner.Items,
            TestPartner.Prices,
            TestPartner.ShipTos,
            TestPartner.DefaultShipTo,
            ControlNumbers.First,
            TestPartner.Clock);
        string json = JsonSerializer.Serialize(result.ToPlaygroundResult(), EdiPlaygroundJsonContext.Default.EdiPlaygroundResult);
        return JsonDocument.Parse(json).RootElement;
    }

    [Fact]
    public void The_clean_result_has_the_contract_shape_in_camel_case_without_nulls()
    {
        JsonElement root = Json("clean");

        root.EnumerateObject().Select(property => property.Name).ShouldBe(["partnerId", "segments", "envelope", "document", "mapping", "ack997", "ack855"]);
        root.GetProperty("partnerId").GetString().ShouldBe("BIGBOX");
        root.GetProperty("segments").GetArrayLength().ShouldBe(17);
        JsonElement isa = root.GetProperty("segments")[0];
        (isa.GetProperty("position").GetInt32(), isa.GetProperty("id").GetString(), isa.GetProperty("elements").GetArrayLength()).ShouldBe((1, "ISA", 16));
        JsonElement envelope = root.GetProperty("envelope");
        envelope.GetProperty("status").GetString().ShouldBe("accepted");
        envelope.GetProperty("interchangeControlNumber").GetString().ShouldBe("000000101");
        envelope.GetProperty("errors").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public void The_parsed_order_and_mapping_carry_the_contract_fields()
    {
        JsonElement root = Json("price-variance");

        JsonElement document = root.GetProperty("document");
        document.GetProperty("poNumber").GetString().ShouldBe("4500012348");
        document.GetProperty("requestedDeliveryDate").GetString().ShouldBe("20261217");
        document.GetProperty("lines")[0].GetProperty("productIds").GetProperty("BP").GetString().ShouldBe("BB-200110");
        JsonElement mapping = root.GetProperty("mapping");
        (mapping.GetProperty("customerId").GetString(), mapping.GetProperty("shipToId").GetString(), mapping.GetProperty("acknowledgmentType").GetString(), mapping.GetProperty("hold").GetBoolean())
            .ShouldBe(("BIGBOX", "BIGBOX-DC07", "AC", false));
        mapping.GetProperty("requestedDeliveryDate").GetString().ShouldBe("2026-12-17");
        JsonElement line = mapping.GetProperty("lines")[0];
        line.GetProperty("status").GetString().ShouldBe("price-changed");
        line.GetProperty("variancePercent").GetDecimal().ShouldBe(6.39m);
        line.GetProperty("dollarImpact").GetDecimal().ShouldBe(56.40m);
        line.GetProperty("withinTolerance").GetBoolean().ShouldBeFalse();
        line.TryGetProperty("shipToError", out _).ShouldBeFalse();
        mapping.GetProperty("lines")[1].GetProperty("withinTolerance").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public void A_rejected_envelope_omits_the_document_mapping_and_855()
    {
        JsonElement root = Json("malformed-envelope");

        root.GetProperty("envelope").GetProperty("status").GetString().ShouldBe("rejected");
        root.GetProperty("envelope").GetProperty("errors")[0].GetProperty("code").GetString().ShouldBe("4");
        root.TryGetProperty("document", out _).ShouldBeFalse();
        root.TryGetProperty("mapping", out _).ShouldBeFalse();
        root.TryGetProperty("ack855", out _).ShouldBeFalse();
        root.GetProperty("ack997").GetString()!.ShouldContain("AK5*R*4~");
    }

    [Fact]
    public void A_held_order_has_a_mapping_but_no_855()
    {
        JsonElement root = Json("price-variance", TestPartner.WithAction(VarianceActions.Hold));

        root.GetProperty("mapping").GetProperty("hold").GetBoolean().ShouldBeTrue();
        root.TryGetProperty("ack855", out _).ShouldBeFalse();
    }

    [Fact]
    public void Text_that_cannot_be_read_becomes_a_rejected_envelope_with_a_reader_error_and_no_997()
    {
        InboundResult result = EdiInboundPipeline.Run("nonsense", TestPartner.Profile, TestPartner.Items, TestPartner.Prices, TestPartner.ShipTos, TestPartner.DefaultShipTo, ControlNumbers.First, TestPartner.Clock);

        JsonElement root = JsonDocument.Parse(JsonSerializer.Serialize(result.ToPlaygroundResult(), EdiPlaygroundJsonContext.Default.EdiPlaygroundResult)).RootElement;

        root.GetProperty("segments").GetArrayLength().ShouldBe(0);
        root.GetProperty("envelope").GetProperty("status").GetString().ShouldBe("rejected");
        root.GetProperty("envelope").GetProperty("errors")[0].GetProperty("code").GetString().ShouldBe("READER");
        root.TryGetProperty("ack997", out _).ShouldBeFalse();
    }

    [Fact]
    public void The_parse_shape_holds_segments_envelope_document_and_error()
    {
        InboundResult inspected = EdiInboundPipeline.Inspect("nonsense");

        EdiParseResult parse = PlaygroundConverter.ConvertParse(inspected);

        parse.Segments.ShouldBeEmpty();
        parse.Error.ShouldNotBeNull();
        parse.Envelope.Status.ShouldBe("rejected");
        parse.Document.ShouldBeNull();
    }
}
