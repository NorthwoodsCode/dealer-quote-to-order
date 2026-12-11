namespace DealerQuoteToOrder.MockErp.Events;

/// <summary>Where the mock posts ship and invoice events, and the shared secret it signs them with.</summary>
public sealed class ErpEventsTarget
{
    /// <summary>Environment variable for the Api base address.</summary>
    public const string ApiUrlVariable = "API_URL";

    /// <summary>Environment variable for the shared secret.</summary>
    public const string SecretVariable = "ERP_EVENTS_SECRET";

    /// <summary>Header that carries the shared secret.</summary>
    public const string SecretHeader = "X-Erp-Events-Secret";

    /// <summary>Path of the Api route that receives the events.</summary>
    public const string EventsPath = "/api/v1/internal/erp-events";

    private ErpEventsTarget(Uri? apiUrl, string? secret)
    {
        ApiUrl = apiUrl;
        Secret = secret;
    }

    /// <summary>Base address of the Api, or null when none is configured.</summary>
    public Uri? ApiUrl { get; }

    /// <summary>Shared secret, or null when none is configured.</summary>
    public string? Secret { get; }

    /// <summary>True when both the address and the secret are set.</summary>
    public bool IsConfigured => ApiUrl is not null && !string.IsNullOrEmpty(Secret);

    /// <summary>Reads the address and the secret from configuration; an address that is not an absolute http(s) URL counts as unset.</summary>
    public static ErpEventsTarget From(IConfiguration configuration)
    {
        string? url = configuration[ApiUrlVariable];
        Uri? apiUrl = Uri.TryCreate(url, UriKind.Absolute, out Uri? parsed) && (parsed.Scheme == Uri.UriSchemeHttp || parsed.Scheme == Uri.UriSchemeHttps)
            ? parsed
            : null;
        string? secret = configuration[SecretVariable];
        return new ErpEventsTarget(apiUrl, string.IsNullOrWhiteSpace(secret) ? null : secret);
    }
}
