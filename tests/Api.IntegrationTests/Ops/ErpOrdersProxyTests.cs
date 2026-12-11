using System.Net;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using DealerQuoteToOrder.Api.IntegrationTests.MockErp;

namespace DealerQuoteToOrder.Api.IntegrationTests.Ops;

public sealed class ErpOrdersProxyTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Uri Route = new("/api/v1/ops/erp-orders", UriKind.Relative);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_snapshot_shows_the_batch_and_the_confirmed_order_of_a_submitted_order_with_line_references()
    {
        using HttpClient buyer = await factory.SignedInAsync("buyer@hometown.demo");
        await buyer.AddLineAsync("LAP-8-PINE", qty: 2);
        await buyer.AddLineAsync("LAP-8-SLATE", qty: 1);
        OrderSubmittedDocument submitted = await buyer.SubmitOkAsync("erp-orders-key-1", new { poNumber = "PO-EO" });
        OrderDocument order = await buyer.WaitForOrderAsync(submitted.WebOrderNumber, "Submitted");
        using HttpClient ops = await factory.SignedInOpsAsync();

        using HttpResponseMessage response = await ops.GetAsync(Route, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        OrdersSnapshotDocument snapshot = await response.ReadAsync<OrdersSnapshotDocument>();
        BatchDocument batch = snapshot.Batches.Where(candidate => candidate.Cuor == submitted.WebOrderNumber).ShouldHaveSingleItem();
        batch.Status.ShouldBe("Confirmed");
        batch.ConfirmedOrno.ShouldBe(order.ErpOrderNumber);
        batch.Lines.Select(line => line.Cuor).ShouldBe([$"{submitted.WebOrderNumber}/1", $"{submitted.WebOrderNumber}/2"]);
        snapshot.Orders.Where(candidate => candidate.Cuor == submitted.WebOrderNumber).ShouldHaveSingleItem().Orno.ShouldBe(order.ErpOrderNumber);
    }

    [Fact]
    public async Task With_the_mock_unreachable_the_route_answers_503_ErpUnavailable()
    {
        using HttpClient ops = await factory.SignedInOpsAsync();
        factory.ErpDown = true;
        try
        {
            using HttpResponseMessage response = await ops.GetAsync(Route, Ct);

            response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            (await response.ReadProblemAsync()).Title.ShouldBe("ERP unavailable");
        }
        finally
        {
            factory.ErpDown = false;
        }
    }
}
