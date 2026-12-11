using System.Security.Claims;

namespace DealerQuoteToOrder.Api.Security;

/// <summary>Reads the customer a request is scoped to from the signed-in principal.</summary>
public static class CustomerScope
{
    /// <summary>Gets the customer id claim; false for anonymous callers and for the ops user, who has no customer.</summary>
    public static bool TryGet(ClaimsPrincipal principal, out string customerId)
    {
        customerId = principal.FindFirstValue(DemoClaims.CustomerId) ?? string.Empty;
        return customerId.Length > 0;
    }

    /// <summary>True for the ops role.</summary>
    public static bool IsOps(ClaimsPrincipal principal) => principal.IsInRole(Data.RoleNames.Ops);
}
