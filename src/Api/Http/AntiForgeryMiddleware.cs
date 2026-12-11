using System.Security.Cryptography;
using System.Text;
using DealerQuoteToOrder.Api.Security;
using Microsoft.Net.Http.Headers;

namespace DealerQuoteToOrder.Api.Http;

/// <summary>
/// Double-submit anti-forgery for browser calls. Every response issues a readable
/// <c>XSRF-TOKEN</c> cookie when the request did not carry one; state-changing calls under
/// <c>/api/</c> that are not bearer-authenticated must echo the cookie in <c>X-XSRF-TOKEN</c>. The internal routes are exempt:
/// the ERP mock calls them with a shared secret, not a browser session.
/// </summary>
public sealed class AntiForgeryMiddleware(RequestDelegate next, IProblemDetailsService problemDetails)
{
    /// <summary>Name of the readable anti-forgery cookie.</summary>
    public const string CookieName = "XSRF-TOKEN";

    /// <summary>Name of the header that echoes the cookie.</summary>
    public const string HeaderName = "X-XSRF-TOKEN";

    private const int TokenBytes = 32;
    private const string InternalRoot = "/api/v1/internal";

    /// <summary>Issues the cookie and enforces the header where required.</summary>
    public async Task InvokeAsync(HttpContext context)
    {
        string? presented = context.Request.Cookies.TryGetValue(CookieName, out string? cookie) && IsWellFormed(cookie) ? cookie : null;
        if (presented is null)
        {
            Issue(context);
        }

        if (RequiresCheck(context) && !HeaderMatches(context.Request, presented))
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await problemDetails.WriteAsync(new ProblemDetailsContext
            {
                HttpContext = context,
                ProblemDetails = new()
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Anti-forgery check failed",
                    Detail = $"State-changing browser calls must send the {HeaderName} header with the value of the {CookieName} cookie.",
                },
            });
            return;
        }

        await next(context);
    }

    private static bool RequiresCheck(HttpContext context) =>
        context.Request.Path.StartsWithSegments("/api")
        && !context.Request.Path.StartsWithSegments(InternalRoot)
        && !HttpMethods.IsGet(context.Request.Method)
        && !HttpMethods.IsHead(context.Request.Method)
        && !HttpMethods.IsOptions(context.Request.Method)
        && !context.Request.Headers.ContainsKey(HeaderNames.Authorization)
        && !DemoClaims.IsBearer(context.User);

    private static bool HeaderMatches(HttpRequest request, string? cookie)
    {
        if (cookie is null)
        {
            return false;
        }

        string header = request.Headers[HeaderName].ToString();
        return header.Length > 0
            && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(header), Encoding.UTF8.GetBytes(cookie));
    }

    private static bool IsWellFormed(string token) =>
        token.Length == TokenBytes * 2 && token.All(Uri.IsHexDigit);

    private static void Issue(HttpContext context) =>
        context.Response.Cookies.Append(
            CookieName,
            Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(TokenBytes)),
            new CookieOptions
            {
                HttpOnly = false,
                Secure = context.Request.IsHttps,
                SameSite = Microsoft.AspNetCore.Http.SameSiteMode.Lax,
                Path = "/",
                IsEssential = true,
            });
}
