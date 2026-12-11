namespace DealerQuoteToOrder.Api.Pricing;

/// <summary>How long a cached ERP answer is served without asking the ERP again.</summary>
public sealed class PricingOptions
{
    /// <summary>Configuration key of the time to live in seconds.</summary>
    public const string CacheTtlKey = "Pricing:CacheTtlSeconds";

    /// <summary>Time to live used when none is configured.</summary>
    public const int DefaultCacheTtlSeconds = 30;

    /// <summary>A cached answer younger than this is served as <c>cache</c>; zero turns the cache off for fresh answers.</summary>
    public required TimeSpan CacheTtl { get; init; }

    /// <summary>Reads the options from configuration; a missing or negative value falls back to the default.</summary>
    public static PricingOptions From(IConfiguration configuration)
    {
        int seconds = int.TryParse(configuration[CacheTtlKey], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int parsed)
            ? parsed
            : DefaultCacheTtlSeconds;
        return new PricingOptions { CacheTtl = TimeSpan.FromSeconds(seconds) };
    }
}
