using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using DealerQuoteToOrder.Api.Erp;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Ops;

public sealed class IntegrationLogTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<List<IntegrationLogEntryDocument>> ReadLogAsync(HttpClient ops, string query = "")
    {
        using HttpResponseMessage response = await ops.GetAsync(new Uri($"/api/v1/ops/integration-log{query}", UriKind.Relative), Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.ReadAsync<List<IntegrationLogEntryDocument>>();
    }

    [Fact]
    public async Task G6_Every_log_row_of_a_submit_carries_the_trace_id_the_browser_sent_including_the_dispatchers_rows()
    {
        string traceId = ActivityTraceId.CreateRandom().ToString();
        using HttpClient buyer = await factory.SignedInAsync("buyer@hometown.demo");
        await buyer.AddLineAsync("LAP-8-PINE", qty: 2);
        await buyer.AddLineAsync("LAP-8-SLATE", qty: 1);
        using HttpRequestMessage submit = new(HttpMethod.Post, StorefrontClient.Orders) { Content = JsonContent.Create(new { poNumber = "PO-G6" }) };
        submit.Headers.Add("Idempotency-Key", "g6-key-000001");
        submit.Headers.Add("traceparent", $"00-{traceId}-{ActivitySpanId.CreateRandom()}-01");

        using HttpResponseMessage response = await buyer.SendAsync(submit, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        OrderSubmittedDocument submitted = await response.ReadAsync<OrderSubmittedDocument>();
        OrderDocument order = await buyer.WaitForOrderAsync(submitted.WebOrderNumber, "Submitted");
        using HttpClient ops = await factory.SignedInOpsAsync();
        List<IntegrationLogEntryDocument> rows = await ReadLogAsync(ops, $"?traceId={traceId}");
        List<IntegrationLogEntryDocument> forOrder = await ReadLogAsync(ops, $"?webOrderNumber={submitted.WebOrderNumber}");

        rows.ShouldNotBeEmpty();
        rows.ShouldAllBe(row => row.TraceId == traceId);
        rows.Select(row => row.Transaction).ShouldContain("MockGetPrice");
        forOrder.Select(row => row.Transaction).ShouldContain("AddBatchHead");
        forOrder.Select(row => row.Transaction).ShouldContain("AddBatchLine");
        forOrder.Select(row => row.Transaction).ShouldContain("Confirm");
        forOrder.ShouldAllBe(row => row.TraceId == traceId && row.WebOrderNumber == submitted.WebOrderNumber);
        rows.Where(row => row.WebOrderNumber is not null).Select(row => row.Id).Order().ShouldBe(forOrder.Select(row => row.Id).Order());
        order.Timeline.ShouldAllBe(step => step.TraceId == traceId);
        using HttpResponseMessage outbox = await ops.GetAsync(new Uri("/api/v1/ops/outbox", UriKind.Relative), Ct);
        (await outbox.ReadAsync<List<OutboxEntryDocument>>()).Single(entry => entry.WebOrderNumber == submitted.WebOrderNumber).TraceId.ShouldBe(traceId);
    }

    [Fact]
    public async Task Rows_come_newest_first_the_limit_caps_them_and_the_filters_narrow_them()
    {
        using HttpClient buyer = await factory.SignedInAsync("buyer@lakeside.demo");
        await buyer.AddLineAsync("LAP-8-PINE", qty: 1);
        factory.RejectNextErpCallsWithBusinessError = 1;
        using HttpResponseMessage priced = await buyer.GetAsync(StorefrontClient.Cart, Ct);
        priced.StatusCode.ShouldBe(HttpStatusCode.OK);
        using HttpClient ops = await factory.SignedInOpsAsync();

        List<IntegrationLogEntryDocument> all = await ReadLogAsync(ops);
        List<IntegrationLogEntryDocument> two = await ReadLogAsync(ops, "?limit=2");
        List<IntegrationLogEntryDocument> errors = await ReadLogAsync(ops, "?outcome=error");
        List<IntegrationLogEntryDocument> prices = await ReadLogAsync(ops, "?transaction=MockGetPrice&outcome=ok");

        all.Select(row => row.Id).ShouldBe(all.Select(row => row.Id).OrderDescending().ToList());
        two.Select(row => row.Id).ShouldBe(all.Take(2).Select(row => row.Id));
        errors.ShouldNotBeEmpty();
        errors.ShouldAllBe(row => row.Outcome == "error" && row.ErrorCode == "UNKNOWN_ITEM");
        prices.ShouldNotBeEmpty();
        prices.ShouldAllBe(row => row.Transaction == "MockGetPrice" && row.Outcome == "ok" && row.Direction == "api-to-erp");
    }

    [Fact]
    public async Task The_token_call_shows_up_as_the_oauth_program()
    {
        // Warm and drop the cached token outside the traced activity: when this test runs first in a fresh
        // factory, the warm-up itself fetches a token and must not be logged under the trace id asserted below.
        ErpTokenProvider tokens = factory.Services.GetRequiredService<ErpTokenProvider>();
        await tokens.InvalidateAsync(await tokens.GetTokenAsync(Ct), Ct);
        string traceId = ActivityTraceId.CreateRandom().ToString();
        using Activity activity = new Activity("test.token").SetParentId(ActivityTraceId.CreateFromString(traceId), ActivitySpanId.CreateRandom(), ActivityTraceFlags.Recorded).Start();
        await tokens.GetTokenAsync(Ct);
        using HttpClient ops = await factory.SignedInOpsAsync();

        List<IntegrationLogEntryDocument> rows = await ReadLogAsync(ops, $"?traceId={traceId}&transaction=token");

        IntegrationLogEntryDocument row = rows.ShouldHaveSingleItem();
        row.Program.ShouldBe("oauth");
        row.Outcome.ShouldBe("ok");
        row.Path.ShouldBe("/oauth/token");
    }

    [Theory]
    [InlineData("limit=0")]
    [InlineData("limit=501")]
    [InlineData("traceId=XYZ")]
    [InlineData("outcome=fine")]
    [InlineData("webOrderNumber=12")]
    public async Task A_bad_filter_is_a_400_problem_naming_the_field(string query)
    {
        using HttpClient ops = await factory.SignedInOpsAsync();

        using HttpResponseMessage response = await ops.GetAsync(new Uri($"/api/v1/ops/integration-log?{query}", UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadProblemAsync()).Errors.ShouldNotBeNull().ShouldContainKey(query[..query.IndexOf('=', StringComparison.Ordinal)]);
    }
}
