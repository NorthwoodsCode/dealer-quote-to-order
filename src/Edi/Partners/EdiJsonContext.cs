using System.Text.Json.Serialization;

namespace DealerQuoteToOrder.Edi.Partners;

/// <summary>Source-generated JSON metadata for partner profiles, so the browser build needs no reflection serialization.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    Converters = [typeof(UnitMappingConverter)])]
[JsonSerializable(typeof(PartnerProfile))]
[JsonSerializable(typeof(IReadOnlyDictionary<string, UnitMapping>))]
public sealed partial class EdiJsonContext : JsonSerializerContext;
