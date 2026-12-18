using System.Text.Json;
using DealerQuoteToOrder.Edi.Partners;
using DealerQuoteToOrder.Edi.Tests.Support;
using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Tests.Partners;

public sealed class PartnerProfileTests
{
    private static readonly string Json = File.ReadAllText(TestPartner.PartnerFile("BIGBOX.json"));

    [Fact]
    public void The_committed_BIGBOX_profile_parses_with_every_field()
    {
        PartnerProfile profile = PartnerProfile.Parse(Json);

        (profile.Id, profile.Name, profile.CustomerId, profile.Version).ShouldBe(("BIGBOX", "BigBox Home Centers", "BIGBOX", "004010"));
        profile.Interchange.ShouldBe(new InterchangeIds("ZZ", "BIGBOXDEMO", "ZZ", "NWDEMOSUPPLY", "T"));
        profile.Group.ShouldBe(new GroupIds("BIGBOXDEMO", "NWDEMOSUPPLY"));
        profile.Delimiters.ShouldBe(Delimiters.Default);
        profile.RequiredSegments.ShouldBe(["BEG", "PO1", "CTT"]);
        profile.ItemCrossReference.ShouldBe("BIGBOX-items.csv");
        profile.UnitOfMeasureMap.ShouldBe(new Dictionary<string, UnitMapping> { ["CA"] = new("CT", 1), ["PC"] = new("EA", 1), ["BX"] = new("EA", 6) });
        (profile.PriceTolerancePercent, profile.PriceVarianceAction).ShouldBe((2.0m, "accept-at-contract"));
        (profile.WithinTolerancePrice, profile.ResolvedWithinTolerancePrice).ShouldBe(("po", "po"));
        profile.Acknowledgments.ShouldBe(new AcknowledgmentSettings(true, true));
        profile.ShipNotice.ShouldBe(new ShipNoticeSettings(true, "0999999", "0", true, true));
        profile.Invoice.ShouldBe(new InvoiceSettings(true, 30, 2.0m, 10));
    }

    [Fact]
    public void A_profile_that_leaves_withinTolerancePrice_out_resolves_to_contract()
    {
        string json = Json.Replace("  \"withinTolerancePrice\": \"po\",\n", string.Empty, StringComparison.Ordinal);
        json.ShouldNotContain("withinTolerancePrice");

        PartnerProfile profile = PartnerProfile.Parse(json);

        (profile.WithinTolerancePrice, profile.ResolvedWithinTolerancePrice).ShouldBe((null, "contract"));
    }

    [Fact]
    public void An_explicit_null_withinTolerancePrice_resolves_to_contract()
    {
        string json = Json.Replace("\"withinTolerancePrice\": \"po\"", "\"withinTolerancePrice\": null", StringComparison.Ordinal);

        PartnerProfile profile = PartnerProfile.Parse(json);

        (profile.WithinTolerancePrice, profile.ResolvedWithinTolerancePrice).ShouldBe((null, "contract"));
    }

    [Fact]
    public void Property_names_are_case_insensitive_and_comments_and_trailing_commas_are_tolerated()
    {
        string json = Json.Replace("\"id\": \"BIGBOX\",", "// the partner\n\"ID\": \"BIGBOX\",", StringComparison.Ordinal).Replace("\"termsDiscountDays\": 10", "\"termsDiscountDays\": 10,", StringComparison.Ordinal);

        PartnerProfile.Parse(json).Id.ShouldBe("BIGBOX");
    }

    [Theory]
    [InlineData("{ not json", "not valid JSON")]
    [InlineData("null", "empty")]
    [InlineData("{}", "id is required")]
    public void Unreadable_or_empty_JSON_is_a_configuration_error(string json, string fragment)
    {
        Should.Throw<PartnerConfigurationException>(() => PartnerProfile.Parse(json)).Message.ShouldContain(fragment);
    }

    [Theory]
    [InlineData("\"id\": \"BIGBOX\"", "\"id\": \"BIG BOX\"", "id must be")]
    [InlineData("\"name\": \"BigBox Home Centers\"", "\"name\": \"\"", "name is required")]
    [InlineData("\"customerId\": \"BIGBOX\"", "\"customerId\": null", "customerId is required")]
    [InlineData("\"version\": \"004010\"", "\"version\": \"003010\"", "version must be 004010")]
    [InlineData("\"priceVarianceAction\": \"accept-at-contract\"", "\"priceVarianceAction\": \"shrug\"", "priceVarianceAction must be")]
    [InlineData("\"withinTolerancePrice\": \"po\"", "\"withinTolerancePrice\": \"list\"", "withinTolerancePrice must be po or contract")]
    [InlineData("\"priceTolerancePercent\": 2.0", "\"priceTolerancePercent\": -1", "must not be negative")]
    [InlineData("\"usageIndicator\": \"T\"", "\"usageIndicator\": \"X\"", "usageIndicator must be T or P")]
    [InlineData("\"partnerId\": \"BIGBOXDEMO\",\n    \"ourQualifier\"", "\"partnerId\": \"BIGBOXDEMOISTOOLONG\",\n    \"ourQualifier\"", "at most 15")]
    [InlineData("\"component\": \">\"", "\"component\": \"*\"", "three distinct")]
    [InlineData("\"ourQualifier\": \"ZZ\"", "\"ourQualifier\": \"ZZZ\"", "qualifiers must be 2")]
    [InlineData("\"segment\": \"~\"", "\"segment\": \"A\"", "letters, digits or spaces")]
    [InlineData("\"ourId\": \"NWDEMOSUPPLY\"", "\"ourId\": \"NW*DEMO\"", "must not contain the profile's delimiters")]
    [InlineData("\"gs1CompanyPrefix\": \"0999999\"", "\"gs1CompanyPrefix\": \"12\"", "gs1CompanyPrefix must be 6 to 12 digits")]
    [InlineData("\"extensionDigit\": \"0\"", "\"extensionDigit\": \"A\"", "extensionDigit must be one digit")]
    [InlineData("\"termsNetDays\": 30", "\"termsNetDays\": -1", "terms must not be negative")]
    [InlineData("\"requiredSegments\": [\"BEG\", \"PO1\", \"CTT\"]", "\"requiredSegments\": [\"BEG\", \"\"]", "requiredSegments")]
    [InlineData("\"requiredSegments\": [\"BEG\", \"PO1\", \"CTT\"],", "", "requiredSegments")]
    [InlineData("\"itemCrossReference\": \"BIGBOX-items.csv\"", "\"itemCrossReference\": \"\"", "itemCrossReference is required")]
    [InlineData("\"unitOfMeasureMap\": {\n    \"CA\": \"CT\",\n    \"PC\": \"EA\",\n    \"BX\": { \"uom\": \"EA\", \"factor\": 6 }\n  },", "", "unitOfMeasureMap is required")]
    [InlineData("\"group\": {\n    \"partnerId\": \"BIGBOXDEMO\",\n    \"ourId\": \"NWDEMOSUPPLY\"\n  },", "", "are required")]
    public void A_field_that_breaks_a_rule_names_itself(string from, string to, string message)
    {
        Json.ShouldContain(from);

        Should.Throw<PartnerConfigurationException>(() => PartnerProfile.Parse(Json.Replace(from, to, StringComparison.Ordinal))).Message.ShouldContain(message);
    }

    [Theory]
    [InlineData("{ \"uom\": \"EA\", \"factor\": 0 }")]
    [InlineData("{ \"uom\": \"EA\", \"factor\": -2 }")]
    [InlineData("{ \"uom\": \"EA\", \"factor\": 2.5 }")]
    [InlineData("{ \"uom\": \"EA\", \"factor\": \"6\" }")]
    [InlineData("{ \"uom\": \"EA\" }")]
    [InlineData("{ \"uom\": \"\", \"factor\": 6 }")]
    [InlineData("{ \"uom\": \"  \", \"factor\": 6 }")]
    [InlineData("{ \"factor\": 6 }")]
    [InlineData("\"\"")]
    [InlineData("7")]
    [InlineData("[\"EA\"]")]
    [InlineData("true")]
    [InlineData("null")]
    public void A_unit_mapping_that_breaks_a_rule_names_its_key(string value)
    {
        string json = Json.Replace("{ \"uom\": \"EA\", \"factor\": 6 }", value, StringComparison.Ordinal);

        Should.Throw<PartnerConfigurationException>(() => PartnerProfile.Parse(json)).Message.ShouldContain("unitOfMeasureMap.BX");
    }

    [Fact]
    public void Both_unit_mapping_forms_round_trip_through_the_converter()
    {
        string json = JsonSerializer.Serialize(PartnerProfile.Parse(Json).UnitOfMeasureMap, EdiJsonContext.Default.IReadOnlyDictionaryStringUnitMapping);

        json.ShouldBe("{\"CA\":\"CT\",\"PC\":\"EA\",\"BX\":{\"uom\":\"EA\",\"factor\":6}}");
    }

    [Fact]
    public void Profile_actions_are_recognised()
    {
        VarianceActions.IsProfileAction("hold").ShouldBeTrue();
        VarianceActions.IsProfileAction("accepted").ShouldBeFalse();
        VarianceActions.IsProfileAction(null).ShouldBeFalse();
    }
}
