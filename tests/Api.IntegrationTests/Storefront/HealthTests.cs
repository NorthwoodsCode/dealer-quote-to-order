using System.Net;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Storefront;

public sealed class HealthTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Uri Health = new("/health", UriKind.Relative);

    [Fact]
    public async Task Health_reports_ok_with_database_and_version()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(Health, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        HealthDocument health = await response.ReadAsync<HealthDocument>();
        health.Status.ShouldBe("ok");
        health.Service.ShouldBe("api");
        health.Database.ShouldBe("ok");
        health.Version.ShouldNotBeNullOrWhiteSpace();
        health.Time.ShouldBeInRange(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(1));
    }

    [Fact]
    public async Task Every_response_carries_the_security_headers()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(Health, TestContext.Current.CancellationToken);

        response.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
        response.Headers.GetValues("X-Frame-Options").ShouldBe(["DENY"]);
        response.Headers.GetValues("Referrer-Policy").ShouldBe(["no-referrer"]);
        response.Headers.GetValues("Content-Security-Policy").Single().ShouldContain("default-src 'none'");
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
    }

    [Fact]
    public async Task The_anti_forgery_cookie_is_issued_once_and_readable_by_scripts()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage first = await client.GetAsync(Health, TestContext.Current.CancellationToken);
        using HttpResponseMessage second = await client.GetAsync(Health, TestContext.Current.CancellationToken);

        string issued = first.SetCookieHeader(HttpClientExtensions.XsrfCookie).ShouldNotBeNull();
        issued.ShouldNotContain("httponly", Case.Insensitive);
        issued.ShouldContain("samesite=lax", Case.Insensitive);
        issued.ShouldContain("path=/", Case.Insensitive);
        first.CookieValue(HttpClientExtensions.XsrfCookie).ShouldNotBeNullOrWhiteSpace().Length.ShouldBeGreaterThanOrEqualTo(32);
        second.SetCookieHeader(HttpClientExtensions.XsrfCookie).ShouldBeNull();
    }
}
