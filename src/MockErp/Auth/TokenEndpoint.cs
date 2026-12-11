using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Primitives;

namespace DealerQuoteToOrder.MockErp.Auth;

/// <summary><c>POST /oauth/token</c>: the password and client-credentials grants over a form body.</summary>
public static class TokenEndpoint
{
    private const string PasswordGrant = "password";
    private const string ClientCredentialsGrant = "client_credentials";

    /// <summary>Maps the token route.</summary>
    public static IEndpointRouteBuilder MapOAuth(this IEndpointRouteBuilder routes)
    {
        routes.MapPost("/oauth/token", IssueAsync).WithName("issueToken");
        return routes;
    }

    private static async Task<IResult> IssueAsync(HttpRequest request, MockErpCredentials credentials, TokenIssuer issuer, CancellationToken cancellationToken)
    {
        request.HttpContext.Response.Headers.CacheControl = "no-store";
        request.HttpContext.Response.Headers.Pragma = "no-cache";

        if (!request.HasFormContentType)
        {
            return Error(StatusCodes.Status400BadRequest, "invalid_request", "The body must be application/x-www-form-urlencoded.");
        }

        IFormCollection form = await request.ReadFormAsync(cancellationToken);
        string grantType = Field(form, "grant_type");
        string clientId = Field(form, "client_id");
        string clientSecret = Field(form, "client_secret");
        string? scope = form.TryGetValue("scope", out StringValues scopeValue) && !StringValues.IsNullOrEmpty(scopeValue) ? scopeValue.ToString() : null;

        if (grantType.Length == 0)
        {
            return Error(StatusCodes.Status400BadRequest, "invalid_request", "grant_type is required.");
        }

        if (grantType is not (PasswordGrant or ClientCredentialsGrant))
        {
            return Error(StatusCodes.Status400BadRequest, "unsupported_grant_type", $"grant_type '{grantType}' is not supported; use password or client_credentials.");
        }

        if (clientId.Length == 0 || clientSecret.Length == 0)
        {
            return Error(StatusCodes.Status400BadRequest, "invalid_request", "client_id and client_secret are required.");
        }

        if (!credentials.ClientMatches(clientId, clientSecret))
        {
            return Error(StatusCodes.Status401Unauthorized, "invalid_client", "Unknown client or wrong client secret.");
        }

        if (grantType == PasswordGrant)
        {
            string username = Field(form, "username");
            string password = Field(form, "password");
            if (username.Length == 0 || password.Length == 0)
            {
                return Error(StatusCodes.Status400BadRequest, "invalid_request", "username and password are required for the password grant.");
            }

            if (!credentials.UserMatches(username, password))
            {
                return Error(StatusCodes.Status400BadRequest, "invalid_grant", "Unknown user or wrong password.");
            }
        }

        IssuedToken token = issuer.Issue(grantType, scope);
        return TypedResults.Ok(new TokenResponse(token.AccessToken, "Bearer", TokenIssuer.LifetimeSeconds, token.Scope));
    }

    private static string Field(IFormCollection form, string name) =>
        form.TryGetValue(name, out StringValues value) ? value.ToString().Trim() : string.Empty;

    private static JsonHttpResult<OAuthError> Error(int status, string code, string description) =>
        TypedResults.Json(new OAuthError(code, description), statusCode: status);
}
