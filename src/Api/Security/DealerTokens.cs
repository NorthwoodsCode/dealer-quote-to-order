using System.Security.Cryptography;
using System.Text;

namespace DealerQuoteToOrder.Api.Security;

/// <summary>
/// Per-dealer demo tokens for MCP clients. Each token is derived from the startup admin token and the customer id,
/// so it changes with the admin token and is never stored. A dealer token acts as that customer's first buyer.
/// </summary>
public sealed class DealerTokens(AdminToken adminToken)
{
    /// <summary>The token for one customer.</summary>
    /// <param name="customerId">The customer id.</param>
    public string For(string customerId)
    {
        ArgumentException.ThrowIfNullOrEmpty(customerId);
        return adminToken.DeriveHex(customerId);
    }

    /// <summary>Finds the customer a presented token belongs to, comparing against every customer in constant time.</summary>
    /// <param name="candidate">The presented token.</param>
    /// <param name="customerIds">Every customer id.</param>
    /// <returns>The customer id, or null when the token matches none.</returns>
    public string? Match(string candidate, IEnumerable<string> customerIds)
    {
        ArgumentNullException.ThrowIfNull(customerIds);
        byte[] presented = Encoding.UTF8.GetBytes(candidate);
        string? found = null;
        foreach (string customerId in customerIds)
        {
            if (CryptographicOperations.FixedTimeEquals(presented, Encoding.UTF8.GetBytes(For(customerId))))
            {
                found = customerId;
            }
        }

        return found;
    }
}
