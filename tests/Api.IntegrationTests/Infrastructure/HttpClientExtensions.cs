using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

/// <summary>
/// Browser-like helpers: anti-forgery priming, sign-in, bearer tokens and cookie inspection.
/// </summary>
public static class HttpClientExtensions
{
    /// <summary>Name of the anti-forgery cookie every response issues.</summary>
    public const string XsrfCookie = "XSRF-TOKEN";

    /// <summary>Name of the header that must echo the anti-forgery cookie.</summary>
    public const string XsrfHeader = "X-XSRF-TOKEN";

    /// <summary>Name of the session cookie.</summary>
    public const string SessionCookie = "nw.session";

    /// <summary>
    /// Performs a harmless GET so the anti-forgery cookie is issued, then sends its value in the header on every later call.
    /// </summary>
    public static async Task<string> PrimeAntiForgeryAsync(this HttpClient client)
    {
        using HttpResponseMessage response = await client.GetAsync(new Uri("/api/v1/settings", UriKind.Relative), TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        string token = response.CookieValue(XsrfCookie) ?? throw new InvalidOperationException("No anti-forgery cookie was issued.");
        client.DefaultRequestHeaders.Remove(XsrfHeader);
        client.DefaultRequestHeaders.Add(XsrfHeader, token);
        return token;
    }

    /// <summary>Signs in as a seeded user the way the browser does: primed anti-forgery header plus JSON body.</summary>
    public static async Task<HttpResponseMessage> SignInAsync(this HttpClient client, string email)
    {
        await client.PrimeAntiForgeryAsync();
        return await client.PostAsJsonAsync(new Uri("/api/v1/sessions", UriKind.Relative), new { email }, TestContext.Current.CancellationToken);
    }

    /// <summary>Sends a bearer token on every later call.</summary>
    public static void UseBearer(this HttpClient client, string token) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    /// <summary>Reads the value of a cookie from the response's Set-Cookie headers, or null when it was not set.</summary>
    public static string? CookieValue(this HttpResponseMessage response, string name)
    {
        string? header = response.SetCookieHeader(name);
        if (header is null)
        {
            return null;
        }

        int end = header.IndexOf(';', StringComparison.Ordinal);
        string pair = end < 0 ? header : header[..end];
        return pair[(name.Length + 1)..];
    }

    /// <summary>Returns the full Set-Cookie header for a cookie, or null when it was not set.</summary>
    public static string? SetCookieHeader(this HttpResponseMessage response, string name)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out IEnumerable<string>? values))
        {
            return null;
        }

        return values.FirstOrDefault(value => value.StartsWith(name + "=", StringComparison.Ordinal));
    }

    /// <summary>Reads a problem+json body and checks the media type and the trace id.</summary>
    public static async Task<ProblemDocument> ReadProblemAsync(this HttpResponseMessage response)
    {
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        ProblemDocument? problem = await response.Content.ReadFromJsonAsync<ProblemDocument>(Json.Web, TestContext.Current.CancellationToken);
        problem.ShouldNotBeNull();
        problem.TraceId.ShouldNotBeNullOrWhiteSpace();
        problem.Status.ShouldBe((int)response.StatusCode);
        return problem;
    }

    /// <summary>Reads a JSON body into the given wire shape.</summary>
    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response)
        where T : class
    {
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/json");
        T? body = await response.Content.ReadFromJsonAsync<T>(Json.Web, TestContext.Current.CancellationToken);
        return body.ShouldNotBeNull();
    }
}
