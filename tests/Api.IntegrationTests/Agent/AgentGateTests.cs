using System.Net;
using System.Net.Http.Json;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DealerQuoteToOrder.Api.IntegrationTests.Agent;

public sealed class AgentGateTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<CartDocument> CartOfAsync(string customerId)
    {
        // The storefront's view through the customer's buyer session: a dealer token reaches only the agent routes.
        using HttpClient buyer = await factory.SignedInKeepingCartAsync(customerId == "LAKESIDE" ? "buyer@lakeside.demo" : "buyer@hometown.demo");
        using HttpResponseMessage response = await buyer.GetAsync(StorefrontClient.Cart, Ct);
        return await response.ReadAsync<CartDocument>();
    }

    [Fact]
    public async Task A_caller_without_a_customer_scope_gets_403_and_a_denied_audit_row()
    {
        await factory.ResetAsync();
        using HttpClient admin = factory.AdminClient();

        using HttpResponseMessage response = await admin.GetAsync(AgentClient.Context, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await response.ReadProblemAsync();
        AgentAuditEntryDocument row = (await factory.AuditAsync()).ShouldHaveSingleItem();
        row.Outcome.ShouldBe("denied");
        row.Tool.ShouldBe("get_session_context");
        row.CustomerId.ShouldBeNull();
        row.Reason.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Another_customers_order_gets_403_and_a_denied_audit_row_naming_the_caller()
    {
        await factory.ResetAsync();
        using HttpClient lakeside = factory.DealerClient("LAKESIDE", "mcp");

        using HttpResponseMessage response = await lakeside.GetAsync(new Uri("/api/v1/agent/orders/W-000990", UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await response.ReadProblemAsync()).Detail.ShouldNotBeNull().ShouldContain("another customer");
        AgentAuditEntryDocument row = (await factory.AuditAsync()).ShouldHaveSingleItem();
        row.Outcome.ShouldBe("denied");
        row.Tool.ShouldBe("get_order_status");
        row.CustomerId.ShouldBe("LAKESIDE");
        row.Arguments.ShouldContain("W-000990");
    }

    [Fact]
    public async Task A_quantity_above_the_cap_is_rejected_with_the_reason_and_the_cart_stays_empty()
    {
        await factory.ResetAsync();
        using WebApplicationFactory<ApiAssembly> host = factory.WithSettings(("Agent:MaxLineQuantity", "50"));
        using HttpClient dealer = host.DealerClient("HOMETOWN");

        using HttpResponseMessage response = await dealer.SetLinesAsync(AgentClient.Add("SEALANT-CLR", "EA", 51));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ProblemDocument problem = await response.ReadProblemAsync();
        problem.Errors.ShouldNotBeNull()["changes[0]"].Single().ShouldContain("per-line cap of 50");
        (await CartOfAsync("HOMETOWN")).Lines.ShouldBeEmpty();
        AgentAuditEntryDocument row = (await factory.AuditAsync()).First(entry => entry.Tool == "set_cart_lines");
        row.Outcome.ShouldBe("rejected");
        row.Reason.ShouldNotBeNull().ShouldContain("cap of 50");
    }

    [Fact]
    public async Task An_add_that_would_carry_a_line_over_the_cap_is_rejected_too()
    {
        await factory.ResetAsync();
        using WebApplicationFactory<ApiAssembly> host = factory.WithSettings(("Agent:MaxLineQuantity", "50"));
        using HttpClient dealer = host.DealerClient("HOMETOWN");
        (await dealer.SetLinesAsync(AgentClient.Add("SEALANT-CLR", "EA", 40))).EnsureSuccessStatusCode();

        using HttpResponseMessage response = await dealer.SetLinesAsync(AgentClient.Add("SEALANT-CLR", "EA", 11));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CartOfAsync("HOMETOWN")).Lines.Single().Qty.ShouldBe(40);
    }

    [Fact]
    public async Task A_request_that_would_leave_more_lines_than_the_cap_names_the_change_that_crosses_it()
    {
        await factory.ResetAsync();
        using WebApplicationFactory<ApiAssembly> host = factory.WithSettings(("Agent:MaxCartLines", "2"));
        using HttpClient dealer = host.DealerClient("HOMETOWN");

        using HttpResponseMessage response = await dealer.SetLinesAsync(
            AgentClient.Add("SEALANT-CLR", "EA", 1),
            AgentClient.Add("TRIMBD-1X4-GR", "EA", 1),
            AgentClient.Add("TRIMBD-1X4-WH", "EA", 1));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadProblemAsync()).Errors.ShouldNotBeNull()["changes[2]"].Single().ShouldContain("above the cap of 2");
        (await CartOfAsync("HOMETOWN")).Lines.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_request_that_adds_no_line_is_not_held_to_the_line_cap()
    {
        await factory.ResetAsync();
        using WebApplicationFactory<ApiAssembly> host = factory.WithSettings(("Agent:MaxCartLines", "1"));
        using HttpClient buyer = await factory.SignedInAsync("buyer@hometown.demo");
        await buyer.AddLineAsync("SEALANT-CLR");
        await buyer.AddLineAsync("TRIMBD-1X4-GR");
        using HttpClient dealer = host.DealerClient("HOMETOWN");

        using HttpResponseMessage update = await dealer.SetLinesAsync(new { action = "update", productId = "SEALANT-CLR", uom = "EA", qty = 4 });
        using HttpResponseMessage add = await dealer.SetLinesAsync(AgentClient.Add("TRIMBD-1X4-WH", "EA", 1));

        update.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await update.ReadAsync<CartDocument>()).Lines.Select(line => (line.ProductId, line.Qty)).ShouldBe([("SEALANT-CLR", 4), ("TRIMBD-1X4-GR", 1)], ignoreOrder: true);
        add.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await add.ReadProblemAsync()).Errors.ShouldNotBeNull()["changes[0]"].Single().ShouldContain("above the cap of 1");
    }

    public static TheoryData<object, string> InvalidChanges => new()
    {
        { new { action = "add", productId = "NOPE", uom = "EA", qty = 1 }, "Unknown product" },
        { new { action = "add", productId = "SEALANT-CLR", uom = "PK", qty = 1 }, "not sold in unit" },
        { new { action = "add", productId = "ENTRY-DOOR-SYS", uom = "EA", qty = 1 }, "configurable" },
        { new { action = "update", productId = "SEALANT-CLR", uom = "EA", qty = 3 }, "no SEALANT-CLR line" },
        { new { action = "remove", productId = "SEALANT-CLR", uom = "EA" }, "no SEALANT-CLR line" },
        { new { action = "add", productId = "SEALANT-CLR", uom = "EA", qty = 0 }, "qty must be from 1" },
        { new { action = "swap", productId = "SEALANT-CLR", uom = "EA", qty = 1 }, "action must be" },
    };

    [Theory]
    [MemberData(nameof(InvalidChanges))]
    public async Task An_invalid_change_rejects_the_whole_request_and_nothing_changes(object bad, string reason)
    {
        await factory.ResetAsync();
        using HttpClient dealer = factory.DealerClient("HOMETOWN");

        using HttpResponseMessage response = await dealer.SetLinesAsync(AgentClient.Add("TRIMBD-1X4-GR", "EA", 2), bad);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        KeyValuePair<string, string[]> error = (await response.ReadProblemAsync()).Errors.ShouldNotBeNull().Single();
        error.Key.ShouldBe("changes[1]");
        string message = error.Value.Single();
        message.ShouldContain(reason);
        (await CartOfAsync("HOMETOWN")).Lines.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_request_with_no_changes_is_rejected()
    {
        using HttpClient dealer = factory.DealerClient("HOMETOWN");

        using HttpResponseMessage response = await dealer.SetLinesAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadProblemAsync()).Errors.ShouldNotBeNull().ShouldContainKey("changes");
    }

    [Fact]
    public async Task With_the_kill_switch_off_every_tool_answers_503_and_is_audited_as_disabled_while_status_still_answers()
    {
        await factory.ResetAsync();
        await factory.SetSwitchesAsync(toolsEnabled: false);
        try
        {
            using HttpClient dealer = factory.DealerClient("HOMETOWN", "mcp");
            List<HttpResponseMessage> responses =
            [
                await dealer.GetAsync(AgentClient.Context, Ct),
                await dealer.GetAsync(new Uri("/api/v1/agent/products?q=trim", UriKind.Relative), Ct),
                await dealer.PostAsJsonAsync(AgentClient.Prices, new { lines = new[] { new { productId = "SEALANT-CLR", uom = "EA", qty = 1 } } }, Ct),
                await dealer.GetAsync(AgentClient.Cart, Ct),
                await dealer.SetLinesAsync(AgentClient.Add("SEALANT-CLR", "EA", 1)),
                await dealer.GetAsync(new Uri("/api/v1/agent/orders", UriKind.Relative), Ct),
                await dealer.GetAsync(new Uri("/api/v1/agent/orders/W-000990", UriKind.Relative), Ct),
            ];

            foreach (HttpResponseMessage response in responses)
            {
                response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
                (await response.ReadProblemAsync()).Type.ShouldNotBeNull().ShouldEndWith("agent-tools-disabled");
                response.Dispose();
            }

            AgentStatusDocument status = await dealer.StatusAsync();
            status.ToolsEnabled.ShouldBeFalse();
            (await factory.AuditAsync()).Select(row => row.Outcome).ShouldAllBe(outcome => outcome == "disabled");
            (await factory.AuditAsync()).Count.ShouldBe(7);
        }
        finally
        {
            await factory.SetSwitchesAsync(toolsEnabled: true);
        }
    }

    [Fact]
    public async Task Switching_the_tools_back_on_restores_them()
    {
        await factory.SetSwitchesAsync(toolsEnabled: false);
        await factory.SetSwitchesAsync(toolsEnabled: true);
        using HttpClient dealer = factory.DealerClient("HOMETOWN");

        using HttpResponseMessage response = await dealer.GetAsync(AgentClient.Context, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task The_rate_limit_answers_429_with_the_limit_and_retry_time_and_audits_it()
    {
        await factory.ResetAsync();
        using WebApplicationFactory<ApiAssembly> host = factory.WithSettings(("Agent:RateLimitPerMinute", "3"));
        using HttpClient dealer = host.DealerClient("HOMETOWN");
        for (int call = 0; call < 3; call++)
        {
            (await dealer.GetAsync(AgentClient.Context, Ct)).EnsureSuccessStatusCode();
        }

        using HttpResponseMessage limited = await dealer.GetAsync(AgentClient.Context, Ct);
        using HttpClient lakeside = host.DealerClient("LAKESIDE");
        using HttpResponseMessage other = await lakeside.GetAsync(AgentClient.Context, Ct);
        AgentStatusDocument status = await dealer.StatusAsync();

        limited.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        ProblemDocument problem = await limited.ReadProblemAsync();
        problem.Detail.ShouldNotBeNull().ShouldContain("3 tool calls per minute");
        problem.Detail.ShouldContain("Retry in");
        other.StatusCode.ShouldBe(HttpStatusCode.OK);
        status.ToolsEnabled.ShouldBeTrue();
        (await factory.AuditAsync("?outcome=rateLimited")).ShouldHaveSingleItem().Tool.ShouldBe("get_session_context");
    }

    [Fact]
    public async Task The_tool_marks_the_cart_agent_prepared_and_a_manual_change_clears_the_mark()
    {
        await factory.ResetAsync();
        using HttpClient buyer = await factory.SignedInAsync("buyer@hometown.demo");
        using HttpClient dealer = factory.DealerClient("HOMETOWN");

        using HttpResponseMessage set = await dealer.SetLinesAsync(AgentClient.Add("SEALANT-CLR", "EA", 2));
        CartDocument prepared = await set.ReadAsync<CartDocument>();
        using HttpResponseMessage seen = await buyer.GetAsync(StorefrontClient.Cart, Ct);
        CartDocument asBuyer = await seen.ReadAsync<CartDocument>();
        await buyer.AddLineAsync("LAP-8-PINE");
        using HttpResponseMessage afterManual = await buyer.GetAsync(StorefrontClient.Cart, Ct);

        prepared.AgentPrepared.ShouldBeTrue();
        prepared.AgentPreparedAt.ShouldNotBeNull();
        asBuyer.AgentPrepared.ShouldBeTrue();
        (await afterManual.ReadAsync<CartDocument>()).AgentPrepared.ShouldBeFalse();
    }

    [Fact]
    public async Task Update_and_remove_change_the_lines_and_the_prices_follow_the_quantity()
    {
        await factory.ResetAsync();
        using HttpClient dealer = factory.DealerClient("HOMETOWN");
        (await dealer.SetLinesAsync(AgentClient.Add("SEALANT-CLR", "EA", 2), AgentClient.Add("TRIMBD-1X4-GR", "EA", 3))).EnsureSuccessStatusCode();

        using HttpResponseMessage response = await dealer.SetLinesAsync(
            new { action = "update", productId = "SEALANT-CLR", uom = "EA", qty = 7 },
            new { action = "remove", productId = "TRIMBD-1X4-GR", uom = "EA" });

        CartDocument cart = await response.ReadAsync<CartDocument>();
        cart.Lines.Select(line => (line.ProductId, line.Qty, line.UnitPrice)).ShouldBe([("SEALANT-CLR", 7, (decimal?)8.82m)]);
    }

    [Fact]
    public async Task Submitting_an_agent_prepared_cart_makes_an_agent_order_and_clears_the_mark()
    {
        await factory.ResetAsync();
        using HttpClient buyer = await factory.SignedInAsync("buyer@hometown.demo");
        using HttpClient dealer = factory.DealerClient("HOMETOWN");
        (await dealer.SetLinesAsync(AgentClient.Add("SEALANT-CLR", "EA", 2))).EnsureSuccessStatusCode();

        OrderSubmittedDocument submitted = await buyer.SubmitOkAsync("agent-submit-0001", new { poNumber = "PO-AGENT-1" });
        OrderDocument order = await buyer.WaitForOrderAsync(submitted.WebOrderNumber, "Submitted");

        order.Source.ShouldBe("agent");
        (await CartOfAsync("HOMETOWN")).AgentPrepared.ShouldBeFalse();
        await buyer.AddLineAsync("LAP-8-PINE");
        OrderSubmittedDocument manual = await buyer.SubmitOkAsync("agent-submit-0002", new { poNumber = "PO-MANUAL-1" });
        (await buyer.GetOrderAsync(manual.WebOrderNumber)).Source.ShouldBe("web");
    }

    [Fact]
    public async Task Reset_clears_the_audit_log_and_every_agent_mark()
    {
        await factory.ResetAsync();
        using HttpClient dealer = factory.DealerClient("HOMETOWN");
        (await dealer.SetLinesAsync(AgentClient.Add("SEALANT-CLR", "EA", 2))).EnsureSuccessStatusCode();
        (await factory.AuditAsync()).ShouldNotBeEmpty();

        using HttpClient admin = factory.AdminClient();
        using HttpResponseMessage reset = await admin.PostAsync(AgentClient.Reset, content: null, Ct);

        (await reset.ReadAsync<ResetResultDocument>()).Counts["agentAudit"].ShouldBe(0);
        (await factory.AuditAsync()).ShouldBeEmpty();
        CartDocument cart = await CartOfAsync("HOMETOWN");
        cart.AgentPrepared.ShouldBeFalse();
        cart.Lines.ShouldBeEmpty();
    }
}
