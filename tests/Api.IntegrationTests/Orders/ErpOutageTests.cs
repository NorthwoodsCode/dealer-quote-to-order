using System.Net;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using DealerQuoteToOrder.Api.IntegrationTests.MockErp;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Orders;

public sealed class ErpOutageTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task With_cached_prices_and_the_ERP_down_the_order_is_accepted_as_Queued_with_a_pending_outbox_row()
    {
        factory.Dispatcher.Paused = true;
        using HttpClient client = await factory.SignedInAsync("buyer@hometown.demo");
        await client.AddLineAsync("LAP-8-PINE", qty: 2);
        using HttpResponseMessage warm = await client.GetAsync(StorefrontClient.Cart, Ct);
        CartDocument priced = await warm.ReadAsync<CartDocument>();
        factory.ErpDown = true;
        OrderSubmittedDocument submitted;
        try
        {
            submitted = await client.SubmitOkAsync("outage-key-0001", new { poNumber = "PO-OUT-1" });
        }
        finally
        {
            factory.ErpDown = false;
        }

        submitted.Status.ShouldBe("Queued");
        submitted.ErpOrderNumber.ShouldBeNull();
        submitted.PriceConfirmedAtDispatch.ShouldBeTrue();
        OrderDocument order = await client.GetOrderAsync(submitted.WebOrderNumber);
        order.Status.ShouldBe("Queued");
        order.PriceConfirmedAtDispatch.ShouldBeTrue();
        order.Lines.ShouldHaveSingleItem().UnitPrice.ShouldBe(priced.Lines[0].UnitPrice.ShouldNotBeNull());
        order.Timeline.Select(step => step.Message).ShouldBe(["Order accepted"]);
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        int orderId = (await db.Orders.SingleAsync(o => o.WebOrderNumber == submitted.WebOrderNumber, Ct)).Id;
        OutboxMessageEntity outbox = await db.Outbox.SingleAsync(message => message.OrderId == orderId, Ct);
        outbox.Status.ShouldBe(OutboxStatus.Pending);
        outbox.Step.ShouldBe(OutboxStep.None);
        outbox.Attempts.ShouldBe(0);
        outbox.TraceId.ShouldNotBeNullOrWhiteSpace();
        factory.Dispatcher.Paused = false;
        factory.Dispatcher.Wake();
    }

    [Fact]
    public async Task With_no_cached_price_and_the_ERP_down_the_submit_is_503_and_nothing_is_stored()
    {
        using HttpClient client = await factory.SignedInAsync("buyer@lakeside.demo");
        factory.ErpDown = true;
        try
        {
            await client.AddLineAsync("TRIMBD-1X6-PN", qty: 13);
            using HttpResponseMessage response = await client.SubmitAsync("outage-key-0002", new { poNumber = "PO-OUT-2", jobName = "Cabin" });

            response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            await response.ReadProblemAsync();
        }
        finally
        {
            factory.ErpDown = false;
        }

        using HttpResponseMessage cart = await client.GetAsync(StorefrontClient.Cart, Ct);
        (await cart.ReadAsync<CartDocument>()).Lines.ShouldHaveSingleItem();
        using HttpResponseMessage list = await client.GetAsync(StorefrontClient.Orders, Ct);
        (await list.ReadAsync<List<OrderSummaryDocument>>()).ShouldNotContain(summary => summary.PoNumber == "PO-OUT-2");
        using HttpClient erp = await factory.CreateErpClientAsync();
        (await erp.GetOrdersAsync()).Batches.ShouldNotContain(batch => batch.Cuno == "LAKESIDE" && batch.Lines.Any(line => line.Orqt == "13"));
    }
}
