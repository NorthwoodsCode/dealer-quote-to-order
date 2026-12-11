namespace DealerQuoteToOrder.Api.Erp;

/// <summary>The shared secret the ERP mock presents when it posts ship and invoice events.</summary>
public sealed class ErpEventsOptions
{
    /// <summary>Environment variable that carries the secret.</summary>
    public const string SecretVariable = "ERP_EVENTS_SECRET";

    /// <summary>Header that carries the secret.</summary>
    public const string SecretHeader = "X-Erp-Events-Secret";

    /// <summary>The secret, or null when none is configured; the events route then answers 401.</summary>
    public string? Secret { get; init; }

    /// <summary>Reads the secret from configuration; blank counts as not set.</summary>
    public static ErpEventsOptions From(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        string? secret = configuration[SecretVariable];
        return new ErpEventsOptions { Secret = string.IsNullOrWhiteSpace(secret) ? null : secret };
    }
}
