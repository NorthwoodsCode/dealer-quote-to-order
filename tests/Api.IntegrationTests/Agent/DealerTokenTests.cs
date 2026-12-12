using System.Net;
using System.Security.Cryptography;
using System.Text;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Agent;

public sealed class DealerTokenTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly Uri Tokens = new("/api/v1/ops/agent/tokens", UriKind.Relative);

    private static string Derive(string customerId) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(ApiFactory.AdminToken), Encoding.UTF8.GetBytes(customerId)));

    private async Task<List<DealerTokenDocument>> ListTokensAsync()
    {
        using HttpClient admin = factory.CreateClient();
        admin.UseBearer(ApiFactory.AdminToken);
        using HttpResponseMessage response = await admin.GetAsync(Tokens, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.ReadAsync<List<DealerTokenDocument>>();
    }

    [Fact]
    public async Task The_ops_tokens_route_lists_one_derived_token_per_customer()
    {
        List<DealerTokenDocument> tokens = await ListTokensAsync();

        tokens.Select(token => token.CustomerId).ShouldBe(["BIGBOX", "HOMETOWN", "LAKESIDE"]);
        tokens.Single(token => token.CustomerId == "HOMETOWN").Token.ShouldBe(Derive("HOMETOWN"));
        tokens.Single(token => token.CustomerId == "HOMETOWN").CustomerName.ShouldBe("Hometown Lumber");
        tokens.Select(token => token.Token).ShouldBeUnique();
    }

    [Fact]
    public async Task A_dealer_token_acts_as_that_customers_buyer_on_the_agent_routes()
    {
        using HttpClient dealer = factory.CreateClient();
        dealer.UseBearer(Derive("LAKESIDE"));

        using HttpResponseMessage orders = await dealer.GetAsync(new Uri("/api/v1/agent/orders", UriKind.Relative), Ct);
        using HttpResponseMessage cart = await dealer.GetAsync(AgentClient.Cart, Ct);

        orders.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await orders.ReadAsync<List<OrderSummaryDocument>>()).ShouldBeEmpty();
        (await cart.ReadAsync<CartDocument>()).CustomerId.ShouldBe("LAKESIDE");
    }

    [Fact]
    public async Task A_dealer_token_cannot_read_another_customers_order()
    {
        using HttpClient dealer = factory.CreateClient();
        dealer.UseBearer(Derive("LAKESIDE"));

        using HttpResponseMessage response = await dealer.GetAsync(new Uri("/api/v1/agent/orders/W-000990", UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_dealer_token_is_refused_outside_the_agent_routes()
    {
        using HttpClient dealer = factory.CreateClient();
        dealer.UseBearer(Derive("HOMETOWN"));

        using HttpResponseMessage cart = await dealer.GetAsync(StorefrontClient.Cart, Ct);
        using HttpResponseMessage orders = await dealer.GetAsync(StorefrontClient.Orders, Ct);
        using HttpResponseMessage submit = await dealer.SubmitAsync("dealer-token-submit-0001", new { poNumber = "PO-TOKEN-1" });
        using HttpResponseMessage agent = await dealer.GetAsync(AgentClient.Context, Ct);

        cart.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        orders.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        submit.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await submit.ReadProblemAsync()).Detail.ShouldNotBeNull().ShouldContain("/api/v1/agent");
        agent.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Ops_routes_refuse_a_dealer_token()
    {
        using HttpClient dealer = factory.CreateClient();
        dealer.UseBearer(Derive("HOMETOWN"));

        using HttpResponseMessage tokens = await dealer.GetAsync(Tokens, Ct);
        using HttpResponseMessage log = await dealer.GetAsync(new Uri("/api/v1/ops/outbox", UriKind.Relative), Ct);

        tokens.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        log.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task The_admin_token_still_works_and_an_unknown_token_is_unauthorized()
    {
        using HttpClient admin = factory.CreateClient();
        admin.UseBearer(ApiFactory.AdminToken);
        using HttpClient stranger = factory.CreateClient();
        stranger.UseBearer(Derive("NOBODY"));

        using HttpResponseMessage adminCall = await admin.GetAsync(new Uri("/api/v1/ops/outbox", UriKind.Relative), Ct);
        using HttpResponseMessage strangerCall = await stranger.GetAsync(StorefrontClient.Orders, Ct);

        adminCall.StatusCode.ShouldBe(HttpStatusCode.OK);
        strangerCall.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task The_ops_tokens_route_is_closed_to_buyers_and_the_signed_out()
    {
        using HttpClient buyer = await factory.SignedInAsync("buyer@hometown.demo");
        using HttpClient anonymous = factory.CreateClient();

        using HttpResponseMessage asBuyer = await buyer.GetAsync(Tokens, Ct);
        using HttpResponseMessage asAnonymous = await anonymous.GetAsync(Tokens, Ct);

        asBuyer.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        asAnonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
