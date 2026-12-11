using System.Security.Cryptography;
using System.Text;

namespace DealerQuoteToOrder.MockErp.Auth;

/// <summary>
/// The one OAuth client and the one service user the mock accepts. Values come from the
/// environment (dev.sh generates them); anything missing is generated for this run and printed.
/// </summary>
public sealed class MockErpCredentials
{
    /// <summary>Environment variable for the client id.</summary>
    public const string ClientIdVariable = "MOCKERP_CLIENT_ID";

    /// <summary>Environment variable for the client secret.</summary>
    public const string ClientSecretVariable = "MOCKERP_CLIENT_SECRET";

    /// <summary>Environment variable for the service user name.</summary>
    public const string ServiceUserVariable = "MOCKERP_SERVICE_USER";

    /// <summary>Environment variable for the service user password.</summary>
    public const string ServicePasswordVariable = "MOCKERP_SERVICE_PASSWORD";

    private readonly byte[] clientSecretBytes;
    private readonly byte[] servicePasswordBytes;

    private MockErpCredentials(string clientId, string clientSecret, string serviceUser, string servicePassword, IReadOnlyList<string> generated)
    {
        ClientId = clientId;
        ClientSecret = clientSecret;
        ServiceUser = serviceUser;
        ServicePassword = servicePassword;
        Generated = generated;
        clientSecretBytes = Encoding.UTF8.GetBytes(clientSecret);
        servicePasswordBytes = Encoding.UTF8.GetBytes(servicePassword);
    }

    /// <summary>OAuth client id.</summary>
    public string ClientId { get; }

    /// <summary>OAuth client secret.</summary>
    public string ClientSecret { get; }

    /// <summary>Service user name for the password grant.</summary>
    public string ServiceUser { get; }

    /// <summary>Service user password for the password grant.</summary>
    public string ServicePassword { get; }

    /// <summary>Names of the variables that were missing and got generated values.</summary>
    public IReadOnlyList<string> Generated { get; }

    /// <summary>Reads the four values from configuration, generating any that are missing.</summary>
    public static MockErpCredentials From(IConfiguration configuration)
    {
        List<string> generated = [];
        string clientId = Resolve(configuration, ClientIdVariable, () => "northwoods-storefront", generated);
        string clientSecret = Resolve(configuration, ClientSecretVariable, RandomHex, generated);
        string serviceUser = Resolve(configuration, ServiceUserVariable, () => "svc-storefront", generated);
        string servicePassword = Resolve(configuration, ServicePasswordVariable, RandomHex, generated);
        return new MockErpCredentials(clientId, clientSecret, serviceUser, servicePassword, generated);
    }

    /// <summary>Constant-time check of a presented client id and secret.</summary>
    public bool ClientMatches(string clientId, string clientSecret) =>
        string.Equals(clientId, ClientId, StringComparison.Ordinal)
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(clientSecret), clientSecretBytes);

    /// <summary>Constant-time check of a presented user name and password.</summary>
    public bool UserMatches(string username, string password) =>
        string.Equals(username, ServiceUser, StringComparison.Ordinal)
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(password), servicePasswordBytes);

    private static string Resolve(IConfiguration configuration, string variable, Func<string> fallback, List<string> generated)
    {
        string configured = configuration[variable]?.Trim() ?? string.Empty;
        if (configured.Length > 0)
        {
            return configured;
        }

        generated.Add(variable);
        return fallback();
    }

    private static string RandomHex() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(24));
}
