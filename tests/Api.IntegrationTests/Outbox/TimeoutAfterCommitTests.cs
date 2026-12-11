using System.Net;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using DealerQuoteToOrder.Api.IntegrationTests.MockErp;

namespace DealerQuoteToOrder.Api.IntegrationTests.Outbox;

/// <summary>
/// Gate G3: the ERP creates the order and then the response is lost (<c>timeoutAfterCommit</c>). The dispatcher retries.
/// The ERP does not dedupe, so what the retry does decides whether one order or two exist. These tests are the
/// reproduction of docs/RCA-001-duplicate-order-on-retry.md.
/// </summary>
public sealed class TimeoutAfterCommitTests : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly ApiFactory factory;

    public TimeoutAfterCommitTests(ApiFactory factory)
    {
        this.factory = factory;
        factory.Dispatcher.Paused = true;
    }

    private async Task<(HttpClient Buyer, string WebOrderNumber)> SubmitWithTheNextConfirmLostAsync(string key)
    {
        HttpClient buyer = await factory.SignedInAsync("buyer@hometown.demo");
        await buyer.AddLineAsync("LAP-8-PINE", qty: 3);
        await buyer.AddLineAsync("LAP-8-SLATE", qty: 1);
        OrderSubmittedDocument submitted = await buyer.SubmitOkAsync(key, new { poNumber = "PO-TAC" });
        using HttpClient mock = await factory.CreateErpClientAsync();
        await mock.SetChaosAsync(new { timeoutAfterCommit = true });
        factory.Dispatcher.Paused = false;
        factory.Dispatcher.Wake();
        return (buyer, submitted.WebOrderNumber);
    }

    [Fact]
    public async Task G3_With_the_Confirm_response_lost_the_retry_resumes_and_the_ERP_holds_exactly_one_order()
    {
        (HttpClient buyer, string webOrderNumber) = await SubmitWithTheNextConfirmLostAsync("tac-fixed-0001");
        using (buyer)
        {
            OrderDocument order = await buyer.WaitForOrderAsync(webOrderNumber, "Submitted");

            using HttpClient mock = await factory.CreateErpClientAsync();
            OrdersSnapshotDocument snapshot = await mock.GetOrdersAsync();
            snapshot.Batches.Count(batch => batch.Cuor == webOrderNumber).ShouldBe(1);
            ConfirmedOrderDocument confirmed = snapshot.Orders.Where(candidate => candidate.Cuor == webOrderNumber).ShouldHaveSingleItem();
            order.ErpOrderNumber.ShouldBe(confirmed.Orno);
            confirmed.Lines.Select(line => line.Itno).ShouldBe(["LAP-8-PINE", "LAP-8-SLATE"]);
            order.Timeline.Select(step => step.Step).ShouldContain("DispatchPending");
        }
    }

    [Fact]
    public async Task G3_RCA_001_reproduction_with_pre_fix_mode_the_same_scenario_leaves_two_orders_in_the_ERP()
    {
        using HttpClient ops = await factory.SignedInOpsAsync();
        using HttpResponseMessage on = await ops.PutAsync(new Uri("/api/v1/ops/demo-mode", UriKind.Relative), JsonBody("""{"naiveRetry":true}"""), Ct);
        on.StatusCode.ShouldBe(HttpStatusCode.OK);
        try
        {
            (HttpClient buyer, string webOrderNumber) = await SubmitWithTheNextConfirmLostAsync("tac-naive-0001");
            using (buyer)
            {
                OrderDocument order = await buyer.WaitForOrderAsync(webOrderNumber, "Submitted");

                using HttpClient mock = await factory.CreateErpClientAsync();
                OrdersSnapshotDocument snapshot = await mock.GetOrdersAsync();
                snapshot.Batches.Count(batch => batch.Cuor == webOrderNumber).ShouldBe(2);
                List<ConfirmedOrderDocument> confirmed = [.. snapshot.Orders.Where(candidate => candidate.Cuor == webOrderNumber)];
                confirmed.Count.ShouldBe(2);
                confirmed.Select(candidate => candidate.Orno).ShouldContain(order.ErpOrderNumber!);
                order.Timeline.Select(step => step.Message).ShouldContain("NaiveRetry: restarting from AddBatchHead");
            }
        }
        finally
        {
            using HttpResponseMessage off = await ops.PutAsync(new Uri("/api/v1/ops/demo-mode", UriKind.Relative), JsonBody("""{"naiveRetry":false}"""), Ct);
        }
    }

    private static StringContent JsonBody(string json) => new(json, System.Text.Encoding.UTF8, "application/json");
}
