using System.Security.Cryptography;
using System.Text;

namespace DealerQuoteToOrder.Api.Security;

/// <summary>
/// The startup admin bearer token. Comes from <c>DEMO_ADMIN_TOKEN</c> when set, otherwise it is
/// generated for this run and printed to the console. It is never written to disk by the Api.
/// </summary>
public sealed class AdminToken
{
    /// <summary>Environment variable that supplies the token.</summary>
    public const string Variable = "DEMO_ADMIN_TOKEN";

    private readonly byte[] bytes;

    private AdminToken(string value, bool wasGenerated)
    {
        Value = value;
        WasGenerated = wasGenerated;
        bytes = Encoding.UTF8.GetBytes(value);
    }

    /// <summary>The token itself, for the startup banner.</summary>
    public string Value { get; }

    /// <summary>True when no token was configured and one was generated for this run.</summary>
    public bool WasGenerated { get; }

    /// <summary>Reads the token from configuration or generates a 48-character hex token.</summary>
    public static AdminToken From(IConfiguration configuration)
    {
        string configured = configuration[Variable]?.Trim() ?? string.Empty;
        return configured.Length > 0
            ? new AdminToken(configured, wasGenerated: false)
            : new AdminToken(Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(24)), wasGenerated: true);
    }

    /// <summary>Derives a token from the admin token: lowercase hex of HMAC-SHA256 keyed with the admin token's bytes.</summary>
    /// <param name="message">The text to authenticate, such as a customer id.</param>
    public string DeriveHex(string message) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(bytes, Encoding.UTF8.GetBytes(message)));

    /// <summary>Compares a presented token in constant time.</summary>
    public bool Matches(string candidate) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(candidate), bytes);
}
