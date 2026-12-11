using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DealerQuoteToOrder.Api.IntegrationTests.Storefront;

public sealed class SessionTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Uri Sessions = new("/api/v1/sessions", UriKind.Relative);
    private static readonly Uri Current = new("/api/v1/sessions/current", UriKind.Relative);
    private static readonly Uri Options = new("/api/v1/sessions/options", UriKind.Relative);

    [Fact]
    public async Task Options_list_the_three_seeded_users_with_their_customers()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(Options, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        List<SessionOptionDocument> options = await response.ReadAsync<List<SessionOptionDocument>>();
        options.ShouldBe(
        [
            new SessionOptionDocument("buyer@hometown.demo", "Hometown Buyer", "buyer", "HOMETOWN", "Hometown Lumber"),
            new SessionOptionDocument("buyer@lakeside.demo", "Lakeside Buyer", "buyer", "LAKESIDE", "Lakeside Builders Supply"),
            new SessionOptionDocument("ops@northwoods.demo", "Northwoods Ops", "ops", null, null),
        ]);
    }

    [Fact]
    public async Task Current_session_is_unauthorized_when_signed_out()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(Current, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        ProblemDocument problem = await response.ReadProblemAsync();
        problem.Title.ShouldBe("Unauthorized");
    }

    [Fact]
    public async Task Sign_in_without_the_anti_forgery_header_is_rejected()
    {
        using HttpClient client = factory.CreateClient();
        await client.PrimeAntiForgeryAsync();
        client.DefaultRequestHeaders.Remove(HttpClientExtensions.XsrfHeader);

        using HttpResponseMessage response = await client.PostAsJsonAsync(Sessions, new { email = "buyer@hometown.demo" }, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ProblemDocument problem = await response.ReadProblemAsync();
        problem.Title.ShouldBe("Anti-forgery check failed");
        response.SetCookieHeader(HttpClientExtensions.SessionCookie).ShouldBeNull();
    }

    [Fact]
    public async Task Sign_in_with_a_mismatched_anti_forgery_header_is_rejected()
    {
        using HttpClient client = factory.CreateClient();
        await client.PrimeAntiForgeryAsync();
        client.DefaultRequestHeaders.Remove(HttpClientExtensions.XsrfHeader);
        client.DefaultRequestHeaders.Add(HttpClientExtensions.XsrfHeader, "not-the-cookie-value");

        using HttpResponseMessage response = await client.PostAsJsonAsync(Sessions, new { email = "buyer@hometown.demo" }, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadProblemAsync()).Title.ShouldBe("Anti-forgery check failed");
    }

    [Fact]
    public async Task Sign_in_as_a_buyer_sets_the_session_cookie_and_returns_the_session()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.SignInAsync("buyer@hometown.demo");

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        string cookie = response.SetCookieHeader(HttpClientExtensions.SessionCookie).ShouldNotBeNull();
        cookie.ShouldContain("httponly", Case.Insensitive);
        cookie.ShouldContain("samesite=lax", Case.Insensitive);
        cookie.ShouldContain("path=/", Case.Insensitive);
        SessionDocument session = await response.ReadAsync<SessionDocument>();
        session.ShouldBe(new SessionDocument(
            new SessionUserDocument("buyer@hometown.demo", "Hometown Buyer", "buyer"),
            new NamedReferenceDocument("HOMETOWN", "Hometown Lumber"),
            new NamedReferenceDocument("HOMETOWN-YARD", "Hometown Lumber Main Yard")));
    }

    [Fact]
    public async Task Sign_in_as_ops_omits_customer_and_ship_to()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.SignInAsync("ops@northwoods.demo");

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        json.RootElement.GetProperty("user").GetProperty("role").GetString().ShouldBe("ops");
        json.RootElement.TryGetProperty("customer", out _).ShouldBeFalse();
        json.RootElement.TryGetProperty("shipTo", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task Sign_in_with_an_unknown_email_is_not_found()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.SignInAsync("nobody@hometown.demo");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        ProblemDocument problem = await response.ReadProblemAsync();
        problem.Detail.ShouldNotBeNull().ShouldContain("nobody@hometown.demo");
        response.SetCookieHeader(HttpClientExtensions.SessionCookie).ShouldBeNull();
    }

    [Fact]
    public async Task Sign_in_with_an_empty_email_is_a_validation_problem()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.SignInAsync(string.Empty);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ProblemDocument problem = await response.ReadProblemAsync();
        problem.Errors.ShouldNotBeNull().Keys.ShouldBe(["email"]);
    }

    [Fact]
    public async Task Sign_in_with_malformed_json_is_a_bad_request_problem()
    {
        using HttpClient client = factory.CreateClient();
        await client.PrimeAntiForgeryAsync();
        using StringContent body = new("{\"email\": ", Encoding.UTF8, "application/json");

        using HttpResponseMessage response = await client.PostAsync(Sessions, body, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await response.ReadProblemAsync();
    }

    [Fact]
    public async Task Current_session_reflects_the_signed_in_user()
    {
        using HttpClient client = factory.CreateClient();
        using HttpResponseMessage signIn = await client.SignInAsync("buyer@lakeside.demo");
        signIn.StatusCode.ShouldBe(HttpStatusCode.Created);

        using HttpResponseMessage response = await client.GetAsync(Current, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        SessionDocument session = await response.ReadAsync<SessionDocument>();
        session.User.Email.ShouldBe("buyer@lakeside.demo");
        session.Customer.ShouldNotBeNull().Id.ShouldBe("LAKESIDE");
        session.ShipTo.ShouldNotBeNull().Id.ShouldBe("LAKESIDE-MAIN");
    }

    [Fact]
    public async Task Sign_out_clears_the_session_and_is_idempotent()
    {
        using HttpClient client = factory.CreateClient();
        using HttpResponseMessage signIn = await client.SignInAsync("buyer@hometown.demo");
        signIn.StatusCode.ShouldBe(HttpStatusCode.Created);

        using HttpResponseMessage first = await client.DeleteAsync(Current, TestContext.Current.CancellationToken);
        using HttpResponseMessage afterwards = await client.GetAsync(Current, TestContext.Current.CancellationToken);
        using HttpResponseMessage second = await client.DeleteAsync(Current, TestContext.Current.CancellationToken);

        first.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        first.SetCookieHeader(HttpClientExtensions.SessionCookie).ShouldNotBeNull().ShouldContain("expires=", Case.Insensitive);
        afterwards.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        second.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Sign_out_without_the_anti_forgery_header_is_rejected()
    {
        using HttpClient client = factory.CreateClient();
        using HttpResponseMessage signIn = await client.SignInAsync("buyer@hometown.demo");
        signIn.StatusCode.ShouldBe(HttpStatusCode.Created);
        client.DefaultRequestHeaders.Remove(HttpClientExtensions.XsrfHeader);

        using HttpResponseMessage response = await client.DeleteAsync(Current, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadProblemAsync()).Title.ShouldBe("Anti-forgery check failed");
        using HttpResponseMessage still = await client.GetAsync(Current, TestContext.Current.CancellationToken);
        still.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task An_unknown_session_cookie_is_unauthorized_and_cleared()
    {
        using HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add("Cookie", $"{HttpClientExtensions.SessionCookie}=not-a-real-session");

        using HttpResponseMessage response = await client.GetAsync(Current, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await response.ReadProblemAsync();
        response.SetCookieHeader(HttpClientExtensions.SessionCookie).ShouldNotBeNull().ShouldContain("expires=", Case.Insensitive);
    }

    [Fact]
    public async Task The_admin_bearer_token_resolves_to_the_ops_session()
    {
        using HttpClient client = factory.CreateClient();
        client.UseBearer(ApiFactory.AdminToken);

        using HttpResponseMessage response = await client.GetAsync(Current, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        SessionDocument session = await response.ReadAsync<SessionDocument>();
        session.User.ShouldBe(new SessionUserDocument("ops@northwoods.demo", "Northwoods Ops", "ops"));
        session.Customer.ShouldBeNull();
    }

    [Fact]
    public async Task A_wrong_bearer_token_is_unauthorized()
    {
        using HttpClient client = factory.CreateClient();
        client.UseBearer("not-the-admin-token");

        using HttpResponseMessage response = await client.GetAsync(Current, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await response.ReadProblemAsync();
    }
}
