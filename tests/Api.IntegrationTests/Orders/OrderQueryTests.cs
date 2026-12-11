using System.Net;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Orders;

public sealed class OrderQueryTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<OrderSubmittedDocument> OrderAsync(string email, string key, string? jobName = null)
    {
        using HttpClient client = await factory.SignedInAsync(email);
        await client.AddLineAsync("LAP-8-PINE", qty: 1);
        OrderSubmittedDocument submitted = await client.SubmitOkAsync(key, new { poNumber = "PO-Q-" + key[^2..], jobName });
        await client.WaitForOrderAsync(submitted.WebOrderNumber, "Submitted");
        return submitted;
    }

    [Fact]
    public async Task Signed_out_list_and_detail_are_unauthorized()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage list = await client.GetAsync(StorefrontClient.Orders, Ct);
        using HttpResponseMessage detail = await client.GetAsync(new Uri("/api/v1/orders/W-000001", UriKind.Relative), Ct);

        list.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        detail.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await list.ReadProblemAsync();
    }

    [Fact]
    public async Task A_customer_sees_only_their_own_orders_newest_first_and_ops_sees_all()
    {
        OrderSubmittedDocument first = await OrderAsync("buyer@hometown.demo", "query-key-h01");
        OrderSubmittedDocument other = await OrderAsync("buyer@lakeside.demo", "query-key-l01", "Cabin");
        OrderSubmittedDocument second = await OrderAsync("buyer@hometown.demo", "query-key-h02");

        using HttpClient hometown = await factory.SignedInAsync("buyer@hometown.demo");
        using HttpResponseMessage mine = await hometown.GetAsync(StorefrontClient.Orders, Ct);
        List<OrderSummaryDocument> mineList = await mine.ReadAsync<List<OrderSummaryDocument>>();
        using HttpClient ops = await factory.SignedInOpsAsync();
        using HttpResponseMessage all = await ops.GetAsync(StorefrontClient.Orders, Ct);
        List<OrderSummaryDocument> allList = await all.ReadAsync<List<OrderSummaryDocument>>();

        string[] known = [first.WebOrderNumber, other.WebOrderNumber, second.WebOrderNumber];
        mineList.Select(summary => summary.WebOrderNumber).Where(known.Contains).ShouldBe([second.WebOrderNumber, first.WebOrderNumber]);
        mineList.ShouldNotContain(summary => summary.WebOrderNumber == other.WebOrderNumber);
        OrderSummaryDocument newest = mineList.Single(summary => summary.WebOrderNumber == second.WebOrderNumber);
        newest.Status.ShouldBe("Submitted");
        newest.Source.ShouldBe("web");
        newest.Total.ShouldBe(16.93m);
        newest.ErpOrderNumber.ShouldNotBeNullOrWhiteSpace();
        allList.Select(summary => summary.WebOrderNumber).Where(known.Contains).ShouldBe([second.WebOrderNumber, other.WebOrderNumber, first.WebOrderNumber]);
    }

    [Fact]
    public async Task The_detail_of_another_customers_order_is_forbidden_but_ops_may_read_it()
    {
        OrderSubmittedDocument lakesideOrder = await OrderAsync("buyer@lakeside.demo", "detail-key-l01", "Cabin");
        using HttpClient hometown = await factory.SignedInAsync("buyer@hometown.demo");
        using HttpClient ops = await factory.SignedInOpsAsync();

        using HttpResponseMessage forbidden = await hometown.GetAsync(new Uri($"/api/v1/orders/{lakesideOrder.WebOrderNumber}", UriKind.Relative), Ct);
        OrderDocument readByOps = await ops.GetOrderAsync(lakesideOrder.WebOrderNumber);

        forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await forbidden.ReadProblemAsync();
        readByOps.Customer.Id.ShouldBe("LAKESIDE");
        readByOps.Customer.Name.ShouldNotBeNullOrWhiteSpace();
        readByOps.ShipTo.Name.ShouldNotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData("W-999999")]
    [InlineData("W-12")]
    [InlineData("not-an-order")]
    [InlineData("w-000001")]
    public async Task A_malformed_or_unknown_order_number_is_404(string number)
    {
        using HttpClient client = await factory.SignedInAsync("buyer@hometown.demo");

        using HttpResponseMessage response = await client.GetAsync(new Uri($"/api/v1/orders/{number}", UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await response.ReadProblemAsync();
    }

    [Fact]
    public async Task Order_events_carry_the_trace_id_of_the_request_that_produced_them()
    {
        OrderSubmittedDocument submitted = await OrderAsync("buyer@hometown.demo", "trace-key-h01");
        using HttpClient client = await factory.SignedInAsync("buyer@hometown.demo");

        OrderDocument order = await client.GetOrderAsync(submitted.WebOrderNumber);

        order.Timeline.ShouldAllBe(step => !string.IsNullOrEmpty(step.TraceId));
        order.Timeline.Select(step => step.At).ShouldBe(order.Timeline.Select(step => step.At).Order().ToList());
    }
}
