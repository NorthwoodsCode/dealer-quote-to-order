using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Preview;

/// <summary>
/// Posts the shared preview configurations to the Api as the Hometown buyer. The recorded
/// <c>expected</c> blocks are what <c>PreviewFunctions</c> and the browser build must reproduce.
/// Set <c>RECORD_PREVIEW_FIXTURE=1</c> to rewrite the blocks from the Api instead of asserting.
/// </summary>
public sealed class SharedConfigurationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Uri Validate = new("/api/v1/configurator/entry-door/validate", UriKind.Relative);

    private static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_shared_configuration_returns_its_recorded_result()
    {
        string path = FixturePath();
        JsonNode document = JsonNode.Parse(await File.ReadAllTextAsync(path, Ct))!;
        JsonArray cases = document["cases"]!.AsArray();
        cases.Count.ShouldBe(20);
        bool record = Environment.GetEnvironmentVariable("RECORD_PREVIEW_FIXTURE") == "1";

        using HttpClient client = await factory.SignedInAsync("buyer@hometown.demo");
        List<string> mismatches = [];
        foreach (JsonNode? entry in cases)
        {
            JsonObject testCase = entry!.AsObject();
            using HttpResponseMessage response = await client.PostAsJsonAsync(
                Validate,
                new { selections = testCase["selections"], qty = testCase["qty"] },
                Ct);
            response.StatusCode.ShouldBe(HttpStatusCode.OK, testCase["name"]!.GetValue<string>());

            JsonObject actual = JsonNode.Parse(await response.Content.ReadAsStringAsync(Ct))!.AsObject();
            actual["price"].ShouldNotBeNull();
            JsonObject price = actual["price"]!.AsObject();
            price.Remove("asOf");
            price.Remove("source");

            if (record)
            {
                testCase["expected"] = actual;
            }
            else if (CanonicalJson.Of(testCase["expected"]) != CanonicalJson.Of(actual))
            {
                mismatches.Add(testCase["name"]!.GetValue<string>());
            }
        }

        if (record)
        {
            await File.WriteAllTextAsync(path, document.ToJsonString(Pretty) + "\n", Ct);
        }
        else
        {
            mismatches.ShouldBeEmpty();
        }
    }

    private static string FixturePath()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "tests", "fixtures", "preview-configurations.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new FileNotFoundException("tests/fixtures/preview-configurations.json was not found above the test output folder.");
    }
}
