using System.Text.Json;
using System.Text.Json.Serialization;

namespace DealerQuoteToOrder.Edi.Partners;

/// <summary>Reads a <c>unitOfMeasureMap</c> value as <c>"EA"</c> (factor 1) or <c>{ "uom": "EA", "factor": 6 }</c>; writes the object form.</summary>
public sealed class UnitMappingConverter : JsonConverter<UnitMapping>
{
    private const string MapPath = "$.unitOfMeasureMap";

    /// <inheritdoc />
    public override UnitMapping Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            return new UnitMapping(Uom(reader.GetString()), 1);
        }

        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new MapValueException("must be a unit code or an object with uom and factor");
        }

        string? uom = null;
        int? factor = null;
        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            string name = reader.GetString() ?? string.Empty;
            reader.Read();
            if (name.Equals("uom", StringComparison.OrdinalIgnoreCase))
            {
                uom = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
            }
            else if (name.Equals("factor", StringComparison.OrdinalIgnoreCase))
            {
                factor = reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out int value) ? value : 0;
            }
            else
            {
                throw new MapValueException($"has an unknown property '{name}'");
            }
        }

        if (factor is null or < 1)
        {
            throw new MapValueException("factor must be a whole number of at least 1");
        }

        return new UnitMapping(Uom(uom), factor.Value);
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, UnitMapping value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(value);
        if (value.Factor == 1)
        {
            writer.WriteStringValue(value.Uom);
            return;
        }

        writer.WriteStartObject();
        writer.WriteString("uom", value.Uom);
        writer.WriteNumber("factor", value.Factor);
        writer.WriteEndObject();
    }

    internal static bool IsMapError(JsonException exception) => exception is MapValueException;

    internal static string Describe(JsonException exception)
    {
        string key = exception.Path is { } path && path.StartsWith(MapPath + ".", StringComparison.Ordinal) ? path[(MapPath.Length + 1)..] : "?";
        return $"unitOfMeasureMap.{key} {((MapValueException)exception).Detail}.";
    }

    private static string Uom(string? value) =>
        string.IsNullOrWhiteSpace(value) ? throw new MapValueException("needs a non-empty uom") : value.Trim();

    private sealed class MapValueException(string detail) : JsonException(detail)
    {
        public string Detail { get; } = detail;
    }
}
