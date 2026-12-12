using System.Security.Claims;
using DealerQuoteToOrder.Api.Data.Entities;

namespace DealerQuoteToOrder.Api.Security;

/// <summary>Claim types and principal construction for demo identities.</summary>
public static class DemoClaims
{
    /// <summary>Claim carrying the customer id of a buyer.</summary>
    public const string CustomerId = "customer_id";

    /// <summary>Claim naming how the request authenticated: <see cref="Cookie"/> or <see cref="Bearer"/>.</summary>
    public const string AuthMethod = "auth_method";

    /// <summary>Authenticated with the session cookie.</summary>
    public const string Cookie = "cookie";

    /// <summary>Authenticated with a bearer token.</summary>
    public const string Bearer = "bearer";

    /// <summary>Claim type that narrows a bearer principal to one group of routes.</summary>
    public const string TokenScope = "token_scope";

    /// <summary>The <see cref="TokenScope"/> of a dealer token: only the agent tool routes under <c>/api/v1/agent</c>.</summary>
    public const string AgentScope = "agent";

    /// <summary>Builds the principal for a seeded user.</summary>
    public static ClaimsPrincipal PrincipalFor(DemoUserEntity user, string authMethod, string scheme, string? tokenScope = null)
    {
        List<Claim> claims =
        [
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Name, user.DisplayName),
            new(ClaimTypes.Role, user.Role),
            new(AuthMethod, authMethod),
        ];
        if (user.CustomerId is not null)
        {
            claims.Add(new Claim(CustomerId, user.CustomerId));
        }

        if (tokenScope is not null)
        {
            claims.Add(new Claim(TokenScope, tokenScope));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, scheme, ClaimTypes.Email, ClaimTypes.Role));
    }

    /// <summary>Email of the signed-in user, or null when anonymous.</summary>
    public static string? Email(ClaimsPrincipal principal) => principal.FindFirstValue(ClaimTypes.Email);

    /// <summary>True when the request authenticated with a bearer token.</summary>
    public static bool IsBearer(ClaimsPrincipal principal) => principal.FindFirstValue(AuthMethod) == Bearer;

    /// <summary>Whether the principal came from a dealer token and so may call only the agent tool routes.</summary>
    public static bool IsAgentScoped(ClaimsPrincipal principal) => principal.FindFirstValue(TokenScope) == AgentScope;
}
