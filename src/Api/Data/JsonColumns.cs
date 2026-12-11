using System.Text.Json;

namespace DealerQuoteToOrder.Api.Data;

/// <summary>Serialization of the JSON-valued columns that are stored but never queried.</summary>
public static class JsonColumns
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>Serializes a value to its column text.</summary>
    public static string Write<T>(T value) => JsonSerializer.Serialize(value, Options);

    /// <summary>Reads a column text back into its value.</summary>
    public static T Read<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, Options) ?? throw new InvalidDataException("A JSON column holds null.");
}
