using System.Diagnostics;
using System.Net;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using DealerQuoteToOrder.MockErp.Chaos;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.MockErp;

public sealed class ChaosTests(MockErpFactory factory) : IClassFixture<MockErpFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<HttpClient> FreshClientAsync()
    {
        factory.Services.GetRequiredService<ChaosState>().Reset();
        HttpClient client = await factory.CreateAuthorizedClientAsync();
        using HttpResponseMessage reset = await client.PostResetAsync();
        reset.StatusCode.ShouldBe(HttpStatusCode.OK);
        return client;
    }

    private static async Task<string> BatchWithOneLineAsync(HttpClient client, string cuor)
    {
        ExecuteEnvelopeDocument head = await client.ExecuteAsync("OIS100MI", "AddBatchHead", ("CUNO", "HOMETOWN"), ("CUOR", cuor));
        string batch = head.Record["ORNO"];
        await client.ExecuteAsync("OIS100MI", "AddBatchLine", ("ORNO", batch), ("ITNO", "A"));
        return batch;
    }

    [Fact]
    public async Task The_chaos_routes_need_a_token()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage read = await client.GetAsync(new Uri("/_chaos", UriKind.Relative), Ct);
        using HttpResponseMessage write = await client.PostChaosAsync(new { down = true });

        read.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        write.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_fresh_mock_has_no_faults_and_a_partial_update_keeps_the_other_values()
    {
        using HttpClient client = await FreshClientAsync();

        (await client.GetChaosAsync()).ShouldBe(new ChaosDocument(0, 0d, false, false));
        (await client.SetChaosAsync(new { latencyMs = 40 })).ShouldBe(new ChaosDocument(40, 0d, false, false));
        (await client.SetChaosAsync(new { errorRate = 0.25 })).ShouldBe(new ChaosDocument(40, 0.25d, false, false));
        (await client.SetChaosAsync(new { down = true, timeoutAfterCommit = true })).ShouldBe(new ChaosDocument(40, 0.25d, true, true));
        (await client.GetChaosAsync()).ShouldBe(new ChaosDocument(40, 0.25d, true, true));
    }

    [Theory]
    [InlineData("""{"latencyMs":-1}""")]
    [InlineData("""{"latencyMs":60001}""")]
    [InlineData("""{"errorRate":1.5}""")]
    [InlineData("""{"errorRate":-0.1}""")]
    [InlineData("""{"latencyMs":"slow"}""")]
    public async Task A_value_out_of_range_or_of_the_wrong_type_is_a_400_problem_and_changes_nothing(string body)
    {
        using HttpClient client = await FreshClientAsync();
        using StringContent content = new(body, System.Text.Encoding.UTF8, "application/json");

        using HttpResponseMessage response = await client.PostAsync(new Uri("/_chaos", UriKind.Relative), content, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await response.ReadProblemAsync();
        (await client.GetChaosAsync()).ShouldBe(new ChaosDocument(0, 0d, false, false));
    }

    [Fact]
    public async Task Latency_delays_a_call_by_at_least_the_given_time()
    {
        using HttpClient client = await FreshClientAsync();
        await client.SetChaosAsync(new { latencyMs = 250 });

        Stopwatch clock = Stopwatch.StartNew();
        ExecuteEnvelopeDocument price = await client.ExecuteAsync("MockPricingMI", "MockGetPrice", ("CUNO", "HOMETOWN"), ("ITNO", "LAP-8-PINE"), ("ORQT", "1"), ("ALUN", "EA"));
        clock.Stop();

        price.NrOfSuccessfullTransactions.ShouldBe(1);
        clock.ElapsedMilliseconds.ShouldBeGreaterThanOrEqualTo(240);
    }

    [Fact]
    public async Task A_cancelled_call_during_the_latency_ends_early_without_an_error()
    {
        using HttpClient client = await FreshClientAsync();
        await client.SetChaosAsync(new { latencyMs = 20000 });
        using CancellationTokenSource cancel = new(TimeSpan.FromMilliseconds(150));

        Stopwatch clock = Stopwatch.StartNew();
        await Should.ThrowAsync<OperationCanceledException>(() => client.GetAsync(new Uri("/M3/m3api-rest/v2/execute/OIS100MI/GetBatchHead?ORNO=B000001", UriKind.Relative), cancel.Token));
        clock.Stop();

        clock.ElapsedMilliseconds.ShouldBeLessThan(5000);
    }

    [Fact]
    public async Task Down_answers_503_problem_for_execute_and_the_token_endpoint_but_not_for_health_chaos_or_reset()
    {
        using HttpClient client = await FreshClientAsync();
        await client.SetChaosAsync(new { down = true });

        using HttpResponseMessage execute = await client.SendExecuteAsync("OIS100MI", "GetBatchHead", ("ORNO", "B000001"));
        using HttpResponseMessage orders = await client.GetAsync(new Uri("/_orders", UriKind.Relative), Ct);
        using HttpResponseMessage token = await factory.CreateClient().PostAsync(new Uri("/oauth/token", UriKind.Relative), new FormUrlEncodedContent(new Dictionary<string, string>()), Ct);
        using HttpResponseMessage health = await client.GetAsync(new Uri("/health", UriKind.Relative), Ct);
        (await client.GetChaosAsync()).Down.ShouldBeTrue();
        using HttpResponseMessage reset = await client.PostResetAsync();

        execute.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        await execute.ReadProblemAsync();
        orders.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        token.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        health.StatusCode.ShouldBe(HttpStatusCode.OK);
        reset.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetChaosAsync()).Down.ShouldBeFalse();
    }

    [Fact]
    public async Task An_error_rate_of_one_fails_every_execute_call_with_a_500_problem_and_zero_fails_none()
    {
        using HttpClient client = await FreshClientAsync();
        await client.SetChaosAsync(new { errorRate = 1.0 });

        using HttpResponseMessage failing = await client.SendExecuteAsync("OIS100MI", "GetBatchHead", ("ORNO", "B000001"));
        using HttpResponseMessage inspection = await client.GetAsync(new Uri("/_orders", UriKind.Relative), Ct);
        await client.SetChaosAsync(new { errorRate = 0.0 });
        using HttpResponseMessage healthy = await client.SendExecuteAsync("OIS100MI", "GetBatchHead", ("ORNO", "B000001"));

        failing.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        await failing.ReadProblemAsync();
        inspection.StatusCode.ShouldBe(HttpStatusCode.OK);
        healthy.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Timeout_after_commit_creates_the_order_answers_504_once_and_clears_itself()
    {
        using HttpClient client = await FreshClientAsync();
        string first = await BatchWithOneLineAsync(client, "W-000101");
        string second = await BatchWithOneLineAsync(client, "W-000102");
        await client.SetChaosAsync(new { timeoutAfterCommit = true });

        using HttpResponseMessage lost = await client.SendExecuteAsync("OIS100MI", "Confirm", ("ORNO", first));
        ExecuteEnvelopeDocument next = await client.ExecuteAsync("OIS100MI", "Confirm", ("ORNO", second));

        lost.StatusCode.ShouldBe(HttpStatusCode.GatewayTimeout);
        ProblemDocument problem = await lost.ReadProblemAsync();
        problem.Detail.ShouldBe("Gateway timeout: the response was lost after the order was created");
        (await client.GetChaosAsync()).TimeoutAfterCommit.ShouldBeFalse();
        next.NrOfSuccessfullTransactions.ShouldBe(1);
        OrdersSnapshotDocument snapshot = await client.GetOrdersAsync();
        snapshot.Orders.Count.ShouldBe(2);
        snapshot.Batches.Single(batch => batch.Orno == first).Status.ShouldBe("Confirmed");
    }

    [Fact]
    public async Task Timeout_after_commit_waits_for_a_Confirm_and_ignores_other_calls()
    {
        using HttpClient client = await FreshClientAsync();
        string batch = await BatchWithOneLineAsync(client, "W-000103");
        await client.SetChaosAsync(new { timeoutAfterCommit = true });

        ExecuteEnvelopeDocument read = await client.ExecuteAsync("OIS100MI", "GetBatchHead", ("ORNO", batch));

        read.NrOfSuccessfullTransactions.ShouldBe(1);
        (await client.GetChaosAsync()).TimeoutAfterCommit.ShouldBeTrue();
    }

    [Fact]
    public async Task Reset_clears_the_chaos_settings()
    {
        using HttpClient client = await FreshClientAsync();
        await client.SetChaosAsync(new { latencyMs = 10, errorRate = 0.5, timeoutAfterCommit = true });

        using HttpResponseMessage reset = await client.PostResetAsync();

        reset.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetChaosAsync()).ShouldBe(new ChaosDocument(0, 0d, false, false));
    }

    [Fact]
    public async Task Latency_spares_health_chaos_and_reset_and_delays_the_token_route()
    {
        using HttpClient client = await FreshClientAsync();
        await client.SetChaosAsync(new { latencyMs = 1500 });

        Stopwatch clock = Stopwatch.StartNew();
        using HttpResponseMessage health = await client.GetAsync(new Uri("/health", UriKind.Relative), Ct);
        ChaosDocument chaos = await client.GetChaosAsync();
        using HttpResponseMessage reset = await client.PostResetAsync();
        long controlMs = clock.ElapsedMilliseconds;
        await client.SetChaosAsync(new { latencyMs = 1500 });
        clock.Restart();
        using HttpResponseMessage token = await factory.CreateClient().PostAsync(new Uri("/oauth/token", UriKind.Relative), new FormUrlEncodedContent(new Dictionary<string, string>()), Ct);
        long tokenMs = clock.ElapsedMilliseconds;
        await client.SetChaosAsync(new { latencyMs = 0 });

        health.StatusCode.ShouldBe(HttpStatusCode.OK);
        chaos.LatencyMs.ShouldBe(1500);
        reset.StatusCode.ShouldBe(HttpStatusCode.OK);
        controlMs.ShouldBeLessThan(1000);
        tokenMs.ShouldBeGreaterThanOrEqualTo(1400);
    }

    [Fact]
    public async Task Timeout_after_commit_is_not_consumed_by_a_Confirm_that_fails()
    {
        using HttpClient client = await FreshClientAsync();
        await client.SetChaosAsync(new { timeoutAfterCommit = true });

        using HttpResponseMessage failed = await client.SendExecuteAsync("OIS100MI", "Confirm", ("ORNO", "B999999"));

        failed.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await failed.ReadAsync<ExecuteEnvelopeDocument>()).NrOfFailedTransactions.ShouldBe(1);
        (await client.GetChaosAsync()).TimeoutAfterCommit.ShouldBeTrue();
    }
}
