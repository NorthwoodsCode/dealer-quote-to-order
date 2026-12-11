using System.Security.Claims;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Api.Security;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Agent;

/// <summary>Builds the principal a server-side caller (replay or eval) acts as: the customer's first buyer, the same one a dealer token acts as.</summary>
public static class AgentPrincipals
{
    /// <summary>The first buyer of the customer as a bearer-authenticated principal, or null when the customer has no buyer.</summary>
    public static async Task<ClaimsPrincipal?> ForCustomerAsync(AppDbContext db, string customerId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        DemoUserEntity? buyer = await db.Users.AsNoTracking()
            .Where(user => user.CustomerId == customerId && user.Role == RoleNames.Buyer)
            .OrderBy(user => user.Email)
            .FirstOrDefaultAsync(cancellationToken);
        return buyer is null ? null : DemoClaims.PrincipalFor(buyer, DemoClaims.Bearer, DemoAuthenticationHandler.SchemeName);
    }
}
