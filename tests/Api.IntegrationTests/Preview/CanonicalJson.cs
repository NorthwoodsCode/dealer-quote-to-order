using System.Globalization;
using System.Text.Json.Nodes;

namespace DealerQuoteToOrder.Api.IntegrationTests.Preview;

/// <summary>Renders JSON with sorted keys and numbers by value, so <c>140.00</c> equals <c>140</c>.</summary>
internal static class CanonicalJson
{
    public static string Of(JsonNode? node) => node switch
    {
        null => "null",
        JsonObject obj => "{" + string.Join(",", obj.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"\"{pair.Key}\":{Of(pair.Value)}")) + "}",
        JsonArray array => "[" + string.Join(",", array.Select(Of)) + "]",
        JsonValue value when value.TryGetValue(out decimal number) => number.ToString("0.####", CultureInfo.InvariantCulture),
        _ => node.ToJsonString(),
    };
}
