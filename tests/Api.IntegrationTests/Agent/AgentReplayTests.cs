using System.Net;
using System.Net.Http.Json;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DealerQuoteToOrder.Api.IntegrationTests.Agent;

public sealed class AgentReplayTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Uri Replay = new("/api/v1/ops/agent/replay", UriKind.Relative);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<AgentStatusDocument> WaitForStatusAsync(HttpClient client, Func<AgentStatusDocument, bool> done)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddSeconds(15);
        AgentStatusDocument status = await client.StatusAsync();
        while (!done(status) && DateTimeOffset.UtcNow < deadline)
        {
            await Task.Delay(20, Ct);
            status = await client.StatusAsync();
        }

        done(status).ShouldBeTrue("the replay status did not reach the expected state in time");
        return status;
    }

    [Fact]
    public async Task A_replay_runs_the_recorded_calls_in_the_background_and_the_status_reports_progress()
    {
        await factory.ResetAsync();
        using WebApplicationFactory<ApiAssembly> host = factory.WithSettings(("Agent:ReplayStepDelayMs", "80"));
        using HttpClient admin = host.AdminClient();

        using HttpResponseMessage started = await admin.PostAsJsonAsync(Replay, new { taskId = "reorder-swap-double" }, Ct);

        started.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await started.ReadAsync<AgentReplayStartedDocument>()).ShouldBe(new AgentReplayStartedDocument("reorder-swap-double", "HOMETOWN", 7));
        AgentStatusDocument running = await WaitForStatusAsync(admin, status => status.Replay.Active && status.Replay.Step >= 1);
        running.Replay.TaskId.ShouldBe("reorder-swap-double");
        running.Replay.Total.ShouldBe(7);
        running.Replay.CustomerId.ShouldBe("HOMETOWN");
        await WaitForStatusAsync(admin, status => !status.Replay.Active);
        using HttpClient buyer = await factory.SignedInKeepingCartAsync("buyer@hometown.demo");
        using HttpResponseMessage cartResponse = await buyer.GetAsync(StorefrontClient.Cart, Ct);
        CartDocument cart = await cartResponse.ReadAsync<CartDocument>();
        cart.Lines.Select(line => (line.ProductId, line.Uom, line.Qty, line.UnitPrice)).ShouldBe(
        [
            ("TRIMBD-1X4-GR", "EA", 10, (decimal?)15.21m),
            ("SEALANT-CLR", "EA", 12, (decimal?)8.82m),
            ("CASING-2-PINE", "EA", 4, (decimal?)7.54m),
        ]);
        cart.AgentPrepared.ShouldBeTrue();
        List<AgentAuditEntryDocument> rows = await host.AuditAsync("?channel=replay");
        rows.Count.ShouldBe(7);
        rows.ShouldAllBe(row => row.ReplayTaskId == "reorder-swap-double" && row.Outcome == "ok");
        (await host.AuditAsync("?channel=mcp")).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_second_replay_while_one_runs_answers_409()
    {
        await factory.ResetAsync();
        using WebApplicationFactory<ApiAssembly> host = factory.WithSettings(("Agent:ReplayStepDelayMs", "300"));
        using HttpClient admin = host.AdminClient();
        (await admin.PostAsJsonAsync(Replay, new { taskId = "reorder-swap-double" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Accepted);

        using HttpResponseMessage second = await admin.PostAsJsonAsync(Replay, new { taskId = "reorder-as-is" }, Ct);

        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await second.ReadProblemAsync();
        await host.ResetAsync();
    }

    [Fact]
    public async Task Reset_cancels_a_running_replay_and_it_writes_nothing_afterwards()
    {
        await factory.ResetAsync();
        using WebApplicationFactory<ApiAssembly> host = factory.WithSettings(("Agent:ReplayStepDelayMs", "250"));
        using HttpClient admin = host.AdminClient();
        (await admin.PostAsJsonAsync(Replay, new { taskId = "reorder-swap-double" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await WaitForStatusAsync(admin, status => status.Replay.Active && status.Replay.Step >= 1);

        await host.ResetAsync();

        (await admin.StatusAsync()).Replay.Active.ShouldBeFalse();
        await Task.Delay(600, Ct);
        (await host.AuditAsync()).ShouldBeEmpty();
        using HttpClient buyer = await factory.SignedInKeepingCartAsync("buyer@hometown.demo");
        using HttpResponseMessage cartResponse = await buyer.GetAsync(StorefrontClient.Cart, Ct);
        (await cartResponse.ReadAsync<CartDocument>()).Lines.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_replay_can_start_again_once_the_first_has_finished()
    {
        await factory.ResetAsync();
        using WebApplicationFactory<ApiAssembly> host = factory.WithSettings(("Agent:ReplayStepDelayMs", "0"));
        using HttpClient admin = host.AdminClient();
        (await admin.PostAsJsonAsync(Replay, new { taskId = "over-cap-rejected" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await WaitForStatusAsync(admin, status => !status.Replay.Active);

        using HttpResponseMessage again = await admin.PostAsJsonAsync(Replay, new { taskId = "over-cap-rejected" }, Ct);

        again.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await WaitForStatusAsync(admin, status => !status.Replay.Active);
    }

    [Fact]
    public async Task A_replay_with_the_kill_switch_off_is_audited_as_disabled()
    {
        await factory.ResetAsync();
        await factory.SetSwitchesAsync(toolsEnabled: false);
        try
        {
            using WebApplicationFactory<ApiAssembly> host = factory.WithSettings(("Agent:ReplayStepDelayMs", "0"));
            using HttpClient admin = host.AdminClient();
            (await admin.PostAsJsonAsync(Replay, new { taskId = "over-cap-rejected" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
            await WaitForStatusAsync(admin, status => !status.Replay.Active);

            (await host.AuditAsync("?channel=replay")).ShouldAllBe(row => row.Outcome == "disabled");
        }
        finally
        {
            await factory.SetSwitchesAsync(toolsEnabled: true);
        }
    }

    [Theory]
    [InlineData("{\"taskId\":\"no-such-task\"}", HttpStatusCode.NotFound)]
    [InlineData("{}", HttpStatusCode.BadRequest)]
    [InlineData("{\"taskId\":\"\"}", HttpStatusCode.BadRequest)]
    public async Task Starting_a_replay_with_a_bad_task_is_refused(string body, HttpStatusCode expected)
    {
        using HttpClient admin = factory.AdminClient();
        using StringContent content = new(body, System.Text.Encoding.UTF8, "application/json");

        using HttpResponseMessage response = await admin.PostAsync(Replay, content, Ct);

        response.StatusCode.ShouldBe(expected);
        await response.ReadProblemAsync();
    }
}
