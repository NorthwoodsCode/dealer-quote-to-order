using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using DealerQuoteToOrder.Domain.Preview;

namespace DealerQuoteToOrder.Api.IntegrationTests.Preview;

/// <summary>The preview pricing function must answer exactly what the Api answers through the mock ERP.</summary>
public sealed class PricingParityTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Uri Pricing = new("/api/v1/realtimepricing", UriKind.Relative);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("buyer@hometown.demo", "HOMETOWN", "LAP-8-PINE", "CT", 5)]
    [InlineData("buyer@hometown.demo", "HOMETOWN", "DR-ST-36-80-6P", "EA", 3)]
    [InlineData("buyer@lakeside.demo", "LAKESIDE", "LAP-8-PINE", "PK", 40)]
    [InlineData("buyer@lakeside.demo", "LAKESIDE", "LAP-8-PINE", "EA", 30)]
    public async Task PriceLines_equals_the_Api_answer(string email, string customerId, string productId, string uom, int qty)
    {
        using HttpClient client = await factory.SignedInAsync(email);
        using HttpResponseMessage response = await client.PostAsJsonAsync(Pricing, new { lines = new[] { new { productId, uom, qty } } }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonObject api = JsonNode.Parse(await response.Content.ReadAsStringAsync(Ct))!.AsObject();

        string request = new JsonObject
        {
            ["customerId"] = customerId,
            ["lines"] = new JsonArray(new JsonObject { ["productId"] = productId, ["uom"] = uom, ["qty"] = qty }),
        }.ToJsonString();
        JsonObject preview = JsonNode.Parse(PreviewFunctions.PriceLines(request))!.AsObject();

        foreach (JsonObject result in new[] { api, preview }.Select(document => document["results"]!.AsArray().Single()!.AsObject()))
        {
            result.Remove("asOf");
            result.Remove("source");
        }

        CanonicalJson.Of(preview).ShouldBe(CanonicalJson.Of(api));
    }
}
