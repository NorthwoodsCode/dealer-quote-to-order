using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using DealerQuoteToOrder.Domain.Preview;

namespace DealerQuoteToOrder.Domain.Wasm;

/// <summary>The functions JavaScript calls: JSON string in, JSON string out.</summary>
[SupportedOSPlatform("browser")]
public static partial class PreviewExports
{
    /// <summary>Validates a configuration; see <see cref="PreviewFunctions.ValidateConfiguration"/>.</summary>
    /// <param name="json">The request as JSON.</param>
    /// <returns>The result as JSON.</returns>
    [JSExport]
    public static string ValidateConfiguration(string json) => PreviewFunctions.ValidateConfiguration(json);

    /// <summary>Prices lines; see <see cref="PreviewFunctions.PriceLines"/>.</summary>
    /// <param name="json">The request as JSON.</param>
    /// <returns>The result as JSON.</returns>
    [JSExport]
    public static string PriceLines(string json) => PreviewFunctions.PriceLines(json);
}
