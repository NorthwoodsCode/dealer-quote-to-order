using System.Text.Json.Serialization;

namespace DealerQuoteToOrder.Edi.Playground;

/// <summary>Source-generated JSON metadata for the playground shapes. The Api and WebAssembly both serialize through it, so the output is identical.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(EdiPlaygroundResult))]
[JsonSerializable(typeof(EdiParseResult))]
[JsonSerializable(typeof(EdiParseRequest))]
[JsonSerializable(typeof(EdiAcknowledgeRequest))]
public sealed partial class EdiPlaygroundJsonContext : JsonSerializerContext;
