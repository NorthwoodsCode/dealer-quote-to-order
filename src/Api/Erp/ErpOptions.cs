namespace DealerQuoteToOrder.Api.Erp;

/// <summary>Where the ERP mock lives and the credentials the storefront presents to it.</summary>
public sealed class ErpOptions
{
    /// <summary>Configuration key of the ERP base URL.</summary>
    public const string UrlVariable = "MOCKERP_URL";

    /// <summary>Base URL used when none is configured.</summary>
    public const string DefaultUrl = "http://localhost:5090";

    /// <summary>Base address of the ERP.</summary>
    public required Uri BaseAddress { get; init; }

    /// <summary>OAuth client id.</summary>
    public required string ClientId { get; init; }

    /// <summary>OAuth client secret.</summary>
    public required string ClientSecret { get; init; }

    /// <summary>Service user of the password grant.</summary>
    public required string ServiceUser { get; init; }

    /// <summary>Service user password.</summary>
    public required string ServicePassword { get; init; }

    /// <summary>Reads the options from configuration; credentials default to empty so a missing value fails at the first ERP call, not at startup.</summary>
    public static ErpOptions From(IConfiguration configuration)
    {
        string url = configuration[UrlVariable]?.Trim() ?? string.Empty;
        return new ErpOptions
        {
            BaseAddress = new Uri(url.Length == 0 ? DefaultUrl : url, UriKind.Absolute),
            ClientId = configuration["MOCKERP_CLIENT_ID"] ?? string.Empty,
            ClientSecret = configuration["MOCKERP_CLIENT_SECRET"] ?? string.Empty,
            ServiceUser = configuration["MOCKERP_SERVICE_USER"] ?? string.Empty,
            ServicePassword = configuration["MOCKERP_SERVICE_PASSWORD"] ?? string.Empty,
        };
    }
}
