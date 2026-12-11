using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using DealerQuoteToOrder.Domain.Catalog;
using DealerQuoteToOrder.Domain.Preview;
using DealerQuoteToOrder.Domain.Pricing;
using DealerQuoteToOrder.Domain.Seed;

namespace DealerQuoteToOrder.Domain.Tests.Preview;

public sealed class PreviewFunctionsTests
{
    private const string AsOf = "2026-12-10T00:00:00Z";

    public static TheoryData<string> CaseNames()
    {
        TheoryData<string> names = [];
        foreach (JsonNode? entry in LoadCases())
        {
            names.Add(entry!["name"]!.GetValue<string>());
        }

        return names;
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void A_shared_configuration_returns_the_result_recorded_from_the_Api(string name)
    {
        JsonObject testCase = LoadCases().Single(entry => entry!["name"]!.GetValue<string>() == name)!.AsObject();
        JsonObject request = new()
        {
            ["model"] = testCase["model"]!.DeepClone(),
            ["selections"] = testCase["selections"]!.DeepClone(),
            ["qty"] = testCase["qty"]!.DeepClone(),
            ["customerId"] = testCase["customerId"]?.DeepClone(),
            ["asOf"] = AsOf,
        };

        JsonObject actual = JsonNode.Parse(PreviewFunctions.ValidateConfiguration(request.ToJsonString()))!.AsObject();
        if (testCase["customerId"] is null)
        {
            actual.ContainsKey("price").ShouldBeFalse("an anonymous caller gets no price");
        }
        else
        {
            JsonObject price = actual["price"]!.AsObject();
            price["source"]!.GetValue<string>().ShouldBe(PreviewFunctions.PriceSource);
            price["asOf"]!.GetValue<DateTimeOffset>().ShouldBe(DateTimeOffset.Parse(AsOf, CultureInfo.InvariantCulture));
            price.Remove("asOf");
            price.Remove("source");
        }

        CanonicalJson.Of(actual).ShouldBe(CanonicalJson.Of(testCase["expected"]));
    }

    [Fact]
    public void An_anonymous_validation_has_no_price()
    {
        JsonObject result = Parse(PreviewFunctions.ValidateConfiguration("""{"model":"entry-door","selections":{}}"""));

        result["valid"]!.GetValue<bool>().ShouldBeTrue();
        result.ContainsKey("price").ShouldBeFalse();
        result["leadTimeDays"]!.GetValue<int>().ShouldBe(10);
    }

    [Theory]
    [InlineData("HOMETOWN")]
    [InlineData("LAKESIDE")]
    public void The_configured_total_is_the_customers_contract_price_plus_the_adders(string customerId)
    {
        ContractPrice contract = SeedData.Load().Prices.Single(price => price.CustomerId == customerId && price.ProductId == "ENTRY-DOOR-SYS");

        JsonObject price = Parse(PreviewFunctions.ValidateConfiguration($$"""{"model":"entry-door","selections":{"glass":"halfLite"},"customerId":"{{customerId}}"}"""))["price"]!.AsObject();

        price["base"]!.GetValue<decimal>().ShouldBe(contract.ListPrice);
        price["contractAdjustment"]!.GetValue<decimal>().ShouldBe(contract.ContractUnitPrice - contract.ListPrice);
        price["total"]!.GetValue<decimal>().ShouldBe(contract.ContractUnitPrice + 95.00m);
    }

    [Theory]
    [InlineData("HOMETOWN", "LAP-8-PINE", "CT", 5)]
    [InlineData("HOMETOWN", "DR-ST-36-80-6P", "EA", 3)]
    [InlineData("LAKESIDE", "LAP-8-PINE", "PK", 40)]
    [InlineData("LAKESIDE", "DR-ST-36-80-6P", "EA", 12)]
    public void PriceLines_matches_the_price_calculator(string customerId, string productId, string uom, int qty)
    {
        SeedSnapshot seed = SeedData.Load();
        Product product = seed.Products.Single(candidate => candidate.Id == productId);
        ContractPrice contract = seed.Prices.Single(price => price.CustomerId == customerId && price.ProductId == productId);
        PriceQuote expected = PriceCalculator.Quote(product, contract, uom, qty);

        JsonObject result = Parse(PreviewFunctions.PriceLines(Lines(customerId, (productId, uom, qty))))["results"]!.AsArray().Single()!.AsObject();

        result["productId"]!.GetValue<string>().ShouldBe(productId);
        result["uom"]!.GetValue<string>().ShouldBe(uom);
        result["qty"]!.GetValue<int>().ShouldBe(qty);
        result["unitPrice"]!.GetValue<decimal>().ShouldBe(expected.UnitPrice);
        result["extendedPrice"]!.GetValue<decimal>().ShouldBe(expected.ExtendedPrice);
        result["listPrice"]!.GetValue<decimal>().ShouldBe(expected.ListPrice);
        result["currency"]!.GetValue<string>().ShouldBe("USD");
        result["source"]!.GetValue<string>().ShouldBe(PreviewFunctions.PriceSource);

        int factor = product.Unit(uom).Factor;
        JsonArray breaks = result["breaks"]!.AsArray();
        breaks.Count.ShouldBe(contract.Breaks.Count);
        int[] minimums = [.. breaks.Select(priceBreak => priceBreak!["minQty"]!.GetValue<int>())];
        minimums.ShouldBe([.. minimums.Order()]);
        for (int index = 0; index < breaks.Count; index++)
        {
            PriceBreak source = contract.Breaks[index];
            breaks[index]!["minQty"]!.GetValue<int>().ShouldBe((source.MinQty + factor - 1) / factor);
            breaks[index]!["unitPrice"]!.GetValue<decimal>().ShouldBe(Math.Round(source.UnitPrice * factor, 2, MidpointRounding.ToEven));
        }
    }

    [Fact]
    public void PriceLines_prices_several_lines_in_order()
    {
        JsonArray results = Parse(PreviewFunctions.PriceLines(Lines("HOMETOWN", ("LAP-8-PINE", "EA", 7), ("DR-ST-36-80-6P", "EA", 1))))["results"]!.AsArray();

        results.Select(result => result!["productId"]!.GetValue<string>()).ShouldBe(["LAP-8-PINE", "DR-ST-36-80-6P"]);
    }

    [Fact]
    public void An_unknown_model_is_404()
    {
        AssertError(PreviewFunctions.ValidateConfiguration("""{"model":"nope","selections":{}}"""), 404, "model");
    }

    [Fact]
    public void Missing_selections_and_a_zero_quantity_are_400()
    {
        AssertError(PreviewFunctions.ValidateConfiguration("""{"model":"entry-door"}"""), 400, "selections");
        AssertError(PreviewFunctions.ValidateConfiguration("""{"model":"entry-door","selections":{},"qty":0}"""), 400, "qty");
    }

    [Fact]
    public void An_unknown_customer_is_400_for_both_functions()
    {
        AssertError(PreviewFunctions.ValidateConfiguration("""{"model":"entry-door","selections":{},"customerId":"NOBODY"}"""), 400, "customerId");
        AssertError(PreviewFunctions.PriceLines(Lines("NOBODY", ("LAP-8-PINE", "EA", 1))), 400, "customerId");
    }

    [Fact]
    public void PriceLines_rejects_an_unknown_product_an_unknown_unit_and_a_zero_quantity()
    {
        AssertError(PreviewFunctions.PriceLines(Lines("HOMETOWN", ("LAP-8-PINE", "EA", 1), ("NOPE", "EA", 1))), 400, "lines[1].productId");
        AssertError(PreviewFunctions.PriceLines(Lines("HOMETOWN", ("LAP-8-PINE", "XX", 1))), 400, "lines[0].uom");
        AssertError(PreviewFunctions.PriceLines(Lines("HOMETOWN", ("LAP-8-PINE", "EA", 0))), 400, "lines[0].qty");
        AssertError(PreviewFunctions.PriceLines("""{"customerId":"HOMETOWN","lines":[]}"""), 400, "lines");
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    public void A_body_that_is_not_a_request_is_400(string body)
    {
        AssertError(PreviewFunctions.ValidateConfiguration(body), 400, "request");
        AssertError(PreviewFunctions.PriceLines(body), 400, "request");
    }

    private static string Lines(string customerId, params (string ProductId, string Uom, int Qty)[] lines) =>
        JsonSerializer.Serialize(new
        {
            customerId,
            asOf = AsOf,
            lines = lines.Select(line => new { productId = line.ProductId, uom = line.Uom, qty = line.Qty }),
        });

    private static JsonObject Parse(string json) => JsonNode.Parse(json)!.AsObject();

    private static void AssertError(string json, int status, string field)
    {
        JsonObject error = Parse(json)["error"]!.AsObject();
        error["status"]!.GetValue<int>().ShouldBe(status);
        error["field"]!.GetValue<string>().ShouldBe(field);
        error["message"]!.GetValue<string>().ShouldNotBeNullOrWhiteSpace();
    }

    private static JsonArray LoadCases()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "tests", "fixtures", "preview-configurations.json");
            if (File.Exists(candidate))
            {
                return JsonNode.Parse(File.ReadAllText(candidate))!["cases"]!.AsArray();
            }

            directory = directory.Parent;
        }

        throw new FileNotFoundException("tests/fixtures/preview-configurations.json was not found above the test output folder.");
    }
}
