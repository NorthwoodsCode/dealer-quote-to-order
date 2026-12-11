namespace DealerQuoteToOrder.Api.Security;

/// <summary>Writes and clears the HttpOnly session cookie.</summary>
public static class SessionCookie
{
    /// <summary>Cookie name, as named in the storefront contract.</summary>
    public const string Name = "nw.session";

    /// <summary>Sets the cookie for a session.</summary>
    public static void Append(HttpResponse response, DemoSession session) =>
        response.Cookies.Append(Name, session.Id, Options(response.HttpContext.Request.IsHttps, session.ExpiresAt));

    /// <summary>Expires the cookie.</summary>
    public static void Clear(HttpResponse response) =>
        response.Cookies.Delete(Name, Options(response.HttpContext.Request.IsHttps, expires: null));

    private static CookieOptions Options(bool secure, DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = secure,
        SameSite = SameSiteMode.Lax,
        Path = "/",
        IsEssential = true,
        Expires = expires,
    };
}
