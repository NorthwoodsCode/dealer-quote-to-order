using System.Text.Json;
using System.Text.Json.Nodes;
using DealerQuoteToOrder.Domain.Preview;
using DealerQuoteToOrder.Edi.Tests.Support;

namespace DealerQuoteToOrder.Edi.Tests.Playground;

public sealed class PreviewEdiTests
{
    private const string AsOf = "2026-12-10T09:30:00Z";

    private static string Request(string? partnerId = "BIGBOX", string? content = "x", string? profile = null, string? items = null) =>
        new JsonObject
        {
            ["partnerId"] = partnerId,
            ["content"] = content,
            ["profile"] = profile ?? File.ReadAllText(TestPartner.PartnerFile("BIGBOX.json")),
            ["items"] = items ?? File.ReadAllText(TestPartner.PartnerFile("BIGBOX-items.csv")),
            ["asOf"] = AsOf,
        }.ToJsonString();

    private static (int Status, string Field, string Message) Error(string json)
    {
        JsonNode error = JsonNode.Parse(json)!["error"]!;
        return (error["status"]!.GetValue<int>(), error["field"]!.GetValue<string>(), error["message"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("not json", "request")]
    [InlineData("null", "request")]
    public void Bad_JSON_gives_the_preview_error_shape(string body, string field)
    {
        Error(PreviewEdi.BuildAcknowledgments(body)).Status.ShouldBe(400);
        Error(PreviewEdi.BuildAcknowledgments(body)).Field.ShouldBe(field);
        Error(PreviewEdi.ParseInterchange(body)).Field.ShouldBe(field);
    }

    [Fact]
    public void A_missing_partner_id_or_content_is_a_400_naming_the_field()
    {
        Error(PreviewEdi.BuildAcknowledgments(Request(partnerId: null))).Field.ShouldBe("partnerId");
        Error(PreviewEdi.BuildAcknowledgments(Request(content: ""))).Field.ShouldBe("content");
        Error(PreviewEdi.BuildAcknowledgments(Request(content: new string('x', 65537)))).Field.ShouldBe("content");
        Error(PreviewEdi.ParseInterchange("""{ "content": "" }""")).Field.ShouldBe("content");
    }

    [Fact]
    public void A_profile_or_item_file_that_breaks_a_rule_is_a_400_with_the_parser_message()
    {
        Error(PreviewEdi.BuildAcknowledgments(Request(profile: "{}"))).ShouldBe((400, "profile", "id is required."));
        Error(PreviewEdi.BuildAcknowledgments(Request(items: "a,b"))).Field.ShouldBe("items");
    }

    [Fact]
    public void A_partner_id_that_does_not_match_the_profile_is_a_400()
    {
        Error(PreviewEdi.BuildAcknowledgments(Request(partnerId: "OTHER"))).Field.ShouldBe("partnerId");
    }

    [Fact]
    public void A_profile_for_a_customer_that_is_not_seeded_is_a_400()
    {
        string profile = File.ReadAllText(TestPartner.PartnerFile("BIGBOX.json")).Replace("\"customerId\": \"BIGBOX\"", "\"customerId\": \"NOBODY\"", StringComparison.Ordinal);

        Error(PreviewEdi.BuildAcknowledgments(Request(profile: profile))).Field.ShouldBe("profile");
    }

    [Fact]
    public void Text_that_cannot_be_read_gives_a_rejected_envelope_with_a_reader_error()
    {
        JsonNode result = JsonNode.Parse(PreviewEdi.BuildAcknowledgments(Request(content: "nonsense")))!;

        result["envelope"]!["status"]!.GetValue<string>().ShouldBe("rejected");
        result["envelope"]!["errors"]![0]!["code"]!.GetValue<string>().ShouldBe("READER");
        result["ack997"].ShouldBeNull();
    }

    [Fact]
    public void ParseInterchange_reports_the_reader_error_for_text_that_is_not_an_ISA()
    {
        JsonNode result = JsonNode.Parse(PreviewEdi.ParseInterchange("""{ "content": "nonsense" }"""))!;

        result["error"]!.GetValue<string>().ShouldContain("ISA");
        result["segments"]!.AsArray().Count.ShouldBe(0);
        result["envelope"]!["status"]!.GetValue<string>().ShouldBe("rejected");
    }

    [Fact]
    [Trait("DependsOn", "HandWritten")]
    public void BuildAcknowledgments_gives_the_committed_goldens_for_the_clean_fixture()
    {
        JsonNode result = JsonNode.Parse(PreviewEdi.BuildAcknowledgments(Request(content: TestPartner.Fixture("clean"))))!;

        result["ack997"]!.GetValue<string>().ShouldBe(TestPartner.Golden("clean.997.edi"));
        result["ack855"]!.GetValue<string>().ShouldBe(TestPartner.Golden("clean.855.edi"));
        result["mapping"]!["shipToId"]!.GetValue<string>().ShouldBe("BIGBOX-DC07");
        result["envelope"]!["status"]!.GetValue<string>().ShouldBe("accepted");
    }

    [Fact]
    [Trait("DependsOn", "HandWritten")]
    public void ParseInterchange_returns_segments_envelope_and_the_parsed_order()
    {
        string request = new JsonObject { ["content"] = TestPartner.Fixture("clean") }.ToJsonString();

        JsonNode result = JsonNode.Parse(PreviewEdi.ParseInterchange(request))!;

        result["segments"]!.AsArray().Count.ShouldBe(17);
        result["document"]!["poNumber"]!.GetValue<string>().ShouldBe("4500012345");
        result["envelope"]!["status"]!.GetValue<string>().ShouldBe("accepted");
        JsonDocument.Parse(result.ToJsonString()).RootElement.TryGetProperty("error", out _).ShouldBeFalse();
    }
}
