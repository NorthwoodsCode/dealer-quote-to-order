using System.Net;
using System.Net.Http.Json;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Agent;

public sealed class AgentToolTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Get_session_context_says_who_the_agent_acts_for_and_that_there_is_no_submit_tool()
    {
        await factory.ResetAsync();
        using HttpClient dealer = factory.DealerClient("HOMETOWN");

        using HttpResponseMessage response = await dealer.GetAsync(AgentClient.Context, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        AgentContextDocument context = await response.ReadAsync<AgentContextDocument>();
        context.CustomerId.ShouldBe("HOMETOWN");
        context.CustomerName.ShouldBe("Hometown Lumber");
        context.ShipToId.ShouldBe("HOMETOWN-YARD");
        context.UserEmail.ShouldBe("buyer@hometown.demo");
        context.Currency.ShouldBe("USD");
        context.CartLineCount.ShouldBe(0);
        context.AgentPrepared.ShouldBeFalse();
        context.Caps.ShouldBe(new AgentCapsDocument(500, 25, 60));
        context.Note.ShouldContain("no submit tool");
    }

    [Fact]
    public async Task Search_products_matches_every_word_flags_untrusted_content_and_carries_no_prices()
    {
        using HttpClient dealer = factory.DealerClient("HOMETOWN");

        using HttpResponseMessage response = await dealer.GetAsync(new Uri("/api/v1/agent/products?q=trim%20graphite&limit=5", UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        AgentProductSearchDocument search = await response.ReadAsync<AgentProductSearchDocument>();
        search.UntrustedContent.ShouldBeTrue();
        search.Query.ShouldBe("trim graphite");
        search.Products.Select(product => product.Id).ShouldBe(["TRIMBD-1X4-GR"]);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldNotContain("price", Case.Insensitive);
    }

    [Fact]
    public async Task Search_products_puts_a_name_match_before_a_description_match_and_honours_the_limit()
    {
        using HttpClient dealer = factory.DealerClient("HOMETOWN");

        using HttpResponseMessage response = await dealer.GetAsync(new Uri("/api/v1/agent/products?q=trim&limit=2", UriKind.Relative), Ct);

        AgentProductSearchDocument search = await response.ReadAsync<AgentProductSearchDocument>();
        search.Products.Count.ShouldBe(2);
        search.Products.ShouldAllBe(product => product.Name.Contains("Trim", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("limit=0")]
    [InlineData("limit=21")]
    [InlineData("q=a%20b%20c%20d%20e%20f%20g")]
    public async Task Search_products_rejects_bad_input_with_a_problem_and_an_audit_row(string query)
    {
        await factory.ResetAsync();
        using HttpClient dealer = factory.DealerClient("HOMETOWN");

        using HttpResponseMessage response = await dealer.GetAsync(new Uri("/api/v1/agent/products?" + query, UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await response.ReadProblemAsync();
        AgentAuditEntryDocument row = (await factory.AuditAsync()).ShouldHaveSingleItem();
        row.Outcome.ShouldBe("rejected");
        row.Tool.ShouldBe("search_products");
    }

    [Fact]
    public async Task Get_price_and_availability_returns_contract_prices_and_stock_per_warehouse()
    {
        using HttpClient dealer = factory.DealerClient("HOMETOWN");

        using HttpResponseMessage response = await dealer.PostAsJsonAsync(
            AgentClient.Prices,
            new { lines = new[] { new { productId = "TRIMBD-1X4-GR", uom = "EA", qty = 10 }, new { productId = "SEALANT-CLR", uom = "CT", qty = 1 } } },
            Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        AgentPriceAndAvailabilityDocument body = await response.ReadAsync<AgentPriceAndAvailabilityDocument>();
        body.Prices.Results.Select(result => (result.ProductId, result.Uom, result.UnitPrice)).ShouldBe([("TRIMBD-1X4-GR", "EA", 15.21m), ("SEALANT-CLR", "CT", 105.84m)]);
        body.Inventory.Results.Select(result => result.ProductId).ShouldBe(["TRIMBD-1X4-GR", "SEALANT-CLR"]);
        body.Inventory.Results[0].Warehouses.Sum(warehouse => warehouse.Available).ShouldBe(195);
    }

    [Fact]
    public async Task Get_price_and_availability_rejects_an_unknown_product()
    {
        using HttpClient dealer = factory.DealerClient("HOMETOWN");

        using HttpResponseMessage response = await dealer.PostAsJsonAsync(AgentClient.Prices, new { lines = new[] { new { productId = "NOPE", uom = "EA", qty = 1 } } }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadProblemAsync()).Errors.ShouldNotBeNull().ShouldContainKey("lines[0].productId");
    }

    [Fact]
    public async Task Get_cart_returns_the_priced_cart_of_the_dealer()
    {
        await factory.ResetAsync();
        using HttpClient dealer = factory.DealerClient("HOMETOWN");
        (await dealer.SetLinesAsync(AgentClient.Add("TRIMBD-1X4-GR", "EA", 4))).EnsureSuccessStatusCode();

        using HttpResponseMessage response = await dealer.GetAsync(AgentClient.Cart, Ct);

        CartDocument cart = await response.ReadAsync<CartDocument>();
        cart.CustomerId.ShouldBe("HOMETOWN");
        cart.Lines.Select(line => (line.ProductId, line.Qty, line.UnitPrice)).ShouldBe([("TRIMBD-1X4-GR", 4, (decimal?)15.21m)]);
        cart.AgentPrepared.ShouldBeTrue();
        cart.Subtotal.ShouldBe(60.84m);
    }

    [Fact]
    public async Task List_recent_orders_returns_only_the_dealers_orders_newest_first()
    {
        using HttpClient hometown = factory.DealerClient("HOMETOWN");
        using HttpClient lakeside = factory.DealerClient("LAKESIDE");

        using HttpResponseMessage mine = await hometown.GetAsync(new Uri("/api/v1/agent/orders?limit=1", UriKind.Relative), Ct);
        using HttpResponseMessage theirs = await lakeside.GetAsync(new Uri("/api/v1/agent/orders", UriKind.Relative), Ct);

        (await mine.ReadAsync<List<OrderSummaryDocument>>()).Select(order => order.WebOrderNumber).ShouldBe(["W-000990"]);
        (await theirs.ReadAsync<List<OrderSummaryDocument>>()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Get_order_status_returns_the_dealers_order_with_lines_and_timeline()
    {
        using HttpClient dealer = factory.DealerClient("HOMETOWN");

        using HttpResponseMessage response = await dealer.GetAsync(new Uri("/api/v1/agent/orders/W-000990", UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        OrderDocument order = await response.ReadAsync<OrderDocument>();
        order.Lines.Select(line => line.ProductId).ShouldBe(["TRIMBD-1X4-WH", "SEALANT-CLR", "CASING-2-PINE"]);
        order.Timeline.Count.ShouldBe(4);
    }

    [Theory]
    [InlineData("W-009999")]
    [InlineData("nonsense")]
    public async Task Get_order_status_answers_404_for_an_order_that_does_not_exist(string number)
    {
        using HttpClient dealer = factory.DealerClient("HOMETOWN");

        using HttpResponseMessage response = await dealer.GetAsync(new Uri("/api/v1/agent/orders/" + number, UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await response.ReadProblemAsync();
    }

    [Fact]
    public async Task The_status_route_needs_a_signed_in_principal_and_reports_both_switches()
    {
        using HttpClient anonymous = factory.CreateClient();
        using HttpClient dealer = factory.DealerClient("HOMETOWN");

        using HttpResponseMessage refused = await anonymous.GetAsync(AgentClient.Status, Ct);
        AgentStatusDocument status = await dealer.StatusAsync();

        refused.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        status.ToolsEnabled.ShouldBeTrue();
        status.Replay.Active.ShouldBeFalse();
    }

    [Fact]
    public async Task An_anonymous_caller_gets_401_on_every_tool_route()
    {
        using HttpClient anonymous = factory.CreateClient();

        foreach (string path in new[] { "context", "products", "cart", "orders", "orders/W-000990" })
        {
            using HttpResponseMessage response = await anonymous.GetAsync(new Uri("/api/v1/agent/" + path, UriKind.Relative), Ct);
            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, path);
        }
    }

    [Fact]
    public async Task The_channel_header_decides_the_channel_and_replay_cannot_be_claimed_over_http()
    {
        await factory.ResetAsync();
        using HttpClient mcp = factory.DealerClient("HOMETOWN", "mcp");
        using HttpClient forged = factory.DealerClient("HOMETOWN", "replay");
        using HttpClient plain = factory.DealerClient("HOMETOWN");

        (await mcp.GetAsync(AgentClient.Context, Ct)).EnsureSuccessStatusCode();
        (await forged.GetAsync(AgentClient.Context, Ct)).EnsureSuccessStatusCode();
        (await plain.GetAsync(AgentClient.Context, Ct)).EnsureSuccessStatusCode();

        (await factory.AuditAsync()).Select(row => row.Channel).ShouldBe(["api", "api", "mcp"]);
    }

    [Fact]
    public async Task Every_tool_call_writes_one_audit_row_with_its_arguments_user_and_trace()
    {
        await factory.ResetAsync();
        using HttpClient dealer = factory.DealerClient("HOMETOWN", "webmcp");

        (await dealer.GetAsync(new Uri("/api/v1/agent/products?q=sealant", UriKind.Relative), Ct)).EnsureSuccessStatusCode();

        AgentAuditEntryDocument row = (await factory.AuditAsync()).ShouldHaveSingleItem();
        row.Tool.ShouldBe("search_products");
        row.Outcome.ShouldBe("ok");
        row.Channel.ShouldBe("webmcp");
        row.CustomerId.ShouldBe("HOMETOWN");
        row.UserEmail.ShouldBe("buyer@hometown.demo");
        row.Arguments.ShouldContain("sealant");
        row.TraceId.ShouldNotBeNullOrWhiteSpace();
        row.Reason.ShouldBeNull();
    }

    [Fact]
    public async Task Audit_arguments_are_cut_at_two_thousand_characters()
    {
        await factory.ResetAsync();
        using HttpClient dealer = factory.DealerClient("HOMETOWN");
        string longQuery = new('x', 3000);

        using HttpResponseMessage response = await dealer.GetAsync(new Uri("/api/v1/agent/products?q=" + longQuery, UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await factory.AuditAsync()).ShouldHaveSingleItem().Arguments.Length.ShouldBe(2000);
    }
}
