using System.Net;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.MockErp;

public sealed class MockErpTests(MockErpFactory factory) : IClassFixture<MockErpFactory>
{
    private static readonly Uri Token = new("/oauth/token", UriKind.Relative);

    [Fact]
    public async Task The_landing_page_declares_the_unaffiliated_mock_and_the_demo_badge()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/html");
        string html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        html.ShouldContain("unaffiliated mock of an MI-style ERP interface");
        html.ShouldContain("Demo: fictional company and data");
        html.ShouldContain("Simulated");
        response.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
        response.Headers.GetValues("X-Frame-Options").ShouldBe(["DENY"]);
    }

    [Fact]
    public async Task Health_reports_ok()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(new Uri("/health", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        HealthDocument health = await response.ReadAsync<HealthDocument>();
        health.Status.ShouldBe("ok");
        health.Service.ShouldBe("mockerp");
        health.Version.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task The_password_grant_issues_a_bearer_token_that_must_not_be_cached()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.PostAsync(Token, PasswordGrant(), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        TokenDocument token = await response.ReadAsync<TokenDocument>();
        token.TokenType.ShouldBe("Bearer");
        token.AccessToken.Length.ShouldBeGreaterThanOrEqualTo(32);
        token.ExpiresIn.ShouldBeGreaterThan(0);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        response.Headers.Pragma.ToString().ShouldContain("no-cache");
    }

    [Fact]
    public async Task The_client_credentials_grant_issues_a_bearer_token()
    {
        using HttpClient client = factory.CreateClient();
        using FormUrlEncodedContent form = new(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = MockErpFactory.ClientId,
            ["client_secret"] = MockErpFactory.ClientSecret,
            ["scope"] = "erp.execute",
        });

        using HttpResponseMessage response = await client.PostAsync(Token, form, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        TokenDocument token = await response.ReadAsync<TokenDocument>();
        token.TokenType.ShouldBe("Bearer");
        token.Scope.ShouldBe("erp.execute");
    }

    [Fact]
    public async Task Each_token_is_unique()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage first = await client.PostAsync(Token, PasswordGrant(), TestContext.Current.CancellationToken);
        using HttpResponseMessage second = await client.PostAsync(Token, PasswordGrant(), TestContext.Current.CancellationToken);

        (await first.ReadAsync<TokenDocument>()).AccessToken.ShouldNotBe((await second.ReadAsync<TokenDocument>()).AccessToken);
    }

    [Fact]
    public async Task A_wrong_client_secret_is_invalid_client()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.PostAsync(Token, PasswordGrant(clientSecret: "wrong"), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.ReadAsync<OAuthErrorDocument>()).Error.ShouldBe("invalid_client");
    }

    [Fact]
    public async Task A_wrong_password_is_invalid_grant()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.PostAsync(Token, PasswordGrant(password: "wrong"), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadAsync<OAuthErrorDocument>()).Error.ShouldBe("invalid_grant");
    }

    [Fact]
    public async Task An_unsupported_grant_type_is_rejected()
    {
        using HttpClient client = factory.CreateClient();
        using FormUrlEncodedContent form = new(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["client_id"] = MockErpFactory.ClientId,
            ["client_secret"] = MockErpFactory.ClientSecret,
        });

        using HttpResponseMessage response = await client.PostAsync(Token, form, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadAsync<OAuthErrorDocument>()).Error.ShouldBe("unsupported_grant_type");
    }

    [Fact]
    public async Task Missing_fields_are_invalid_request()
    {
        using HttpClient client = factory.CreateClient();
        using FormUrlEncodedContent form = new(new Dictionary<string, string> { ["grant_type"] = "password" });

        using HttpResponseMessage response = await client.PostAsync(Token, form, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        OAuthErrorDocument error = await response.ReadAsync<OAuthErrorDocument>();
        error.Error.ShouldBe("invalid_request");
        error.ErrorDescription.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task A_json_body_is_invalid_request()
    {
        using HttpClient client = factory.CreateClient();
        using StringContent body = new("{\"grant_type\":\"password\"}", System.Text.Encoding.UTF8, "application/json");

        using HttpResponseMessage response = await client.PostAsync(Token, body, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadAsync<OAuthErrorDocument>()).Error.ShouldBe("invalid_request");
    }

    private static FormUrlEncodedContent PasswordGrant(string? clientSecret = null, string? password = null) =>
        new(new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["username"] = MockErpFactory.ServiceUser,
            ["password"] = password ?? MockErpFactory.ServicePassword,
            ["client_id"] = MockErpFactory.ClientId,
            ["client_secret"] = clientSecret ?? MockErpFactory.ClientSecret,
        });
}
