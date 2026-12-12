using System.Text.Encodings.Web;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;

namespace DealerQuoteToOrder.Api.Security;

/// <summary>
/// Authenticates a request from either the admin bearer token or the session cookie. When an
/// <c>Authorization</c> header is present the cookie is ignored, so bearer clients never mix with
/// browser state. The admin token acts as the seeded ops user; a dealer token acts as that customer's first buyer.
/// </summary>
public sealed class DemoAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    AdminToken adminToken,
    DealerTokens dealerTokens,
    SessionStore sessions,
    AppDbContext db) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    /// <summary>Name of the single authentication scheme.</summary>
    public const string SchemeName = "Demo";

    private const string BearerPrefix = "Bearer ";

    /// <inheritdoc />
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Request.Headers.TryGetValue(HeaderNames.Authorization, out StringValues authorization))
        {
            return await AuthenticateBearerAsync(authorization.ToString());
        }

        if (Request.Cookies.TryGetValue(SessionCookie.Name, out string? sessionId) && !string.IsNullOrEmpty(sessionId))
        {
            return await AuthenticateCookieAsync(sessionId);
        }

        return AuthenticateResult.NoResult();
    }

    private async Task<AuthenticateResult> AuthenticateBearerAsync(string authorization)
    {
        if (!authorization.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.Fail("Only bearer authorization is supported.");
        }

        string token = authorization[BearerPrefix.Length..].Trim();
        if (token.Length == 0)
        {
            return AuthenticateResult.Fail("Unknown bearer token.");
        }

        if (!adminToken.Matches(token))
        {
            return await AuthenticateDealerTokenAsync(token);
        }

        DemoUserEntity? ops = await db.Users.AsNoTracking()
            .OrderBy(user => user.Email)
            .FirstOrDefaultAsync(user => user.Role == RoleNames.Ops, Context.RequestAborted);
        return ops is null
            ? AuthenticateResult.Fail("No ops user is seeded.")
            : AuthenticateResult.Success(new AuthenticationTicket(DemoClaims.PrincipalFor(ops, DemoClaims.Bearer, SchemeName), SchemeName));
    }

    private async Task<AuthenticateResult> AuthenticateDealerTokenAsync(string token)
    {
        List<string> customerIds = await db.Customers.AsNoTracking().Select(customer => customer.Id).ToListAsync(Context.RequestAborted);
        string? customerId = dealerTokens.Match(token, customerIds);
        if (customerId is null)
        {
            return AuthenticateResult.Fail("Unknown bearer token.");
        }

        DemoUserEntity? buyer = await db.Users.AsNoTracking()
            .Where(user => user.CustomerId == customerId && user.Role == RoleNames.Buyer)
            .OrderBy(user => user.Email)
            .FirstOrDefaultAsync(Context.RequestAborted);
        return buyer is null
            ? AuthenticateResult.Fail("The customer has no buyer to act as.")
            : AuthenticateResult.Success(new AuthenticationTicket(DemoClaims.PrincipalFor(buyer, DemoClaims.Bearer, SchemeName, DemoClaims.AgentScope), SchemeName));
    }

    private async Task<AuthenticateResult> AuthenticateCookieAsync(string sessionId)
    {
        if (!sessions.TryGet(sessionId, out DemoSession session))
        {
            SessionCookie.Clear(Response);
            return AuthenticateResult.Fail("Unknown or expired session.");
        }

        DemoUserEntity? user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Email == session.Email, Context.RequestAborted);
        if (user is null)
        {
            sessions.Remove(sessionId);
            SessionCookie.Clear(Response);
            return AuthenticateResult.Fail("The session's user no longer exists.");
        }

        return AuthenticateResult.Success(new AuthenticationTicket(DemoClaims.PrincipalFor(user, DemoClaims.Cookie, SchemeName), SchemeName));
    }
}
