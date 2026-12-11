using System.Net;
using System.Net.Http.Json;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Agent;

public sealed class AgentOpsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_settings_route_reports_the_switches_the_caps_and_the_audit_count()
    {
        await factory.ResetAsync();
        using HttpClient admin = factory.AdminClient();

        using HttpResponseMessage response = await admin.GetAsync(AgentClient.Settings, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        AgentSettingsDocument settings = await response.ReadAsync<AgentSettingsDocument>();
        settings.ToolsEnabled.ShouldBeTrue();
        settings.WebMcpEnabled.ShouldBeFalse();
        settings.Caps.ShouldBe(new AgentCapsDocument(500, 25, 60));
        settings.AuditCount.ShouldBe(0);
    }

    [Fact]
    public async Task Putting_the_settings_flips_the_kill_switch_and_the_WebMCP_flag_and_the_public_settings_follow()
    {
        using HttpClient admin = factory.AdminClient();
        try
        {
            using HttpResponseMessage response = await admin.PutAsJsonAsync(AgentClient.Settings, new { toolsEnabled = false, webMcpEnabled = true }, Ct);

            AgentSettingsDocument settings = await response.ReadAsync<AgentSettingsDocument>();
            settings.ToolsEnabled.ShouldBeFalse();
            settings.WebMcpEnabled.ShouldBeTrue();
            using HttpClient anonymous = factory.CreateClient();
            using HttpResponseMessage publicSettings = await anonymous.GetAsync(new Uri("/api/v1/settings", UriKind.Relative), Ct);
            (await publicSettings.Content.ReadAsStringAsync(Ct)).ShouldContain("\"enableWebMcpTools\":true");
            (await admin.StatusAsync()).ShouldBe(new AgentStatusDocument(false, true, new AgentReplayStatusDocument(false, null, null, null, null, null, null)));
        }
        finally
        {
            await factory.SetSwitchesAsync(toolsEnabled: true, webMcpEnabled: false);
        }
    }

    [Fact]
    public async Task Putting_one_flag_leaves_the_other_alone()
    {
        using HttpClient admin = factory.AdminClient();
        try
        {
            using HttpResponseMessage response = await admin.PutAsJsonAsync(AgentClient.Settings, new { webMcpEnabled = true }, Ct);

            AgentSettingsDocument settings = await response.ReadAsync<AgentSettingsDocument>();
            settings.ToolsEnabled.ShouldBeTrue();
            settings.WebMcpEnabled.ShouldBeTrue();
        }
        finally
        {
            await factory.SetSwitchesAsync(webMcpEnabled: false);
        }
    }

    [Fact]
    public async Task Putting_no_flag_is_a_validation_error()
    {
        using HttpClient admin = factory.AdminClient();

        using HttpResponseMessage response = await admin.PutAsJsonAsync(AgentClient.Settings, new { }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await response.ReadProblemAsync();
    }

    [Fact]
    public async Task Every_agent_ops_route_refuses_a_buyer_and_a_dealer_token_and_needs_a_sign_in()
    {
        using HttpClient buyer = await factory.SignedInAsync("buyer@hometown.demo");
        using HttpClient dealer = factory.DealerClient("HOMETOWN");
        using HttpClient anonymous = factory.CreateClient();
        string[] paths = ["settings", "audit", "tokens", "replay-tasks"];

        foreach (string path in paths)
        {
            Uri uri = new("/api/v1/ops/agent/" + path, UriKind.Relative);
            (await buyer.GetAsync(uri, Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, path);
            (await dealer.GetAsync(uri, Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, path);
            (await anonymous.GetAsync(uri, Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized, path);
        }

        (await dealer.PostAsJsonAsync("/api/v1/ops/agent/replay", new { taskId = "reorder-as-is" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await dealer.PutAsJsonAsync(AgentClient.Settings, new { toolsEnabled = false }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task The_audit_route_lists_newest_first_and_filters_by_outcome_tool_channel_and_customer()
    {
        await factory.ResetAsync();
        using HttpClient hometown = factory.DealerClient("HOMETOWN", "mcp");
        using HttpClient lakeside = factory.DealerClient("LAKESIDE", "webmcp");
        (await hometown.GetAsync(AgentClient.Context, Ct)).EnsureSuccessStatusCode();
        (await lakeside.GetAsync(new Uri("/api/v1/agent/orders/W-000990", UriKind.Relative), Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await hometown.GetAsync(AgentClient.Cart, Ct)).EnsureSuccessStatusCode();

        List<AgentAuditEntryDocument> all = await factory.AuditAsync();

        all.Select(row => row.Tool).ShouldBe(["get_cart", "get_order_status", "get_session_context"]);
        all.Select(row => row.Id).ShouldBe([.. all.Select(row => row.Id).OrderDescending()]);
        (await factory.AuditAsync("?outcome=denied")).Select(row => row.CustomerId).ShouldBe(["LAKESIDE"]);
        (await factory.AuditAsync("?tool=get_cart")).ShouldHaveSingleItem().Channel.ShouldBe("mcp");
        (await factory.AuditAsync("?channel=webmcp")).ShouldHaveSingleItem().Tool.ShouldBe("get_order_status");
        (await factory.AuditAsync("?customerId=HOMETOWN&limit=1")).ShouldHaveSingleItem().Tool.ShouldBe("get_cart");
    }

    [Theory]
    [InlineData("outcome=maybe")]
    [InlineData("tool=submit_order")]
    [InlineData("channel=pigeon")]
    [InlineData("limit=0")]
    [InlineData("limit=501")]
    public async Task The_audit_route_rejects_bad_filters(string query)
    {
        using HttpClient admin = factory.AdminClient();

        using HttpResponseMessage response = await admin.GetAsync(new Uri("/api/v1/ops/agent/audit?" + query, UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await response.ReadProblemAsync();
    }

    [Fact]
    public async Task The_replay_tasks_route_lists_the_ten_recorded_tasks_with_their_step_counts()
    {
        using HttpClient admin = factory.AdminClient();

        using HttpResponseMessage response = await admin.GetAsync(new Uri("/api/v1/ops/agent/replay-tasks", UriKind.Relative), Ct);

        List<AgentReplayTaskDocument> tasks = await response.ReadAsync<List<AgentReplayTaskDocument>>();
        tasks.Count.ShouldBe(10);
        AgentReplayTaskDocument gate = tasks.Single(task => task.Id == "reorder-swap-double");
        gate.CustomerId.ShouldBe("HOMETOWN");
        gate.Steps.ShouldBe(7);
        gate.ExpectedLines.ShouldBe(3);
        gate.Prompt.ShouldContain("Reorder");
    }
}
