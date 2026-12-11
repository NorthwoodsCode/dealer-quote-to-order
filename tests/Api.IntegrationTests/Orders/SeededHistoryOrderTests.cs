using System.Net;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Orders;

public sealed class SeededHistoryOrderTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Hometown_sees_the_seeded_history_order_in_its_list()
    {
        using HttpClient buyer = await factory.SignedInAsync("buyer@hometown.demo");

        using HttpResponseMessage response = await buyer.GetAsync(StorefrontClient.Orders, Ct);
        List<OrderSummaryDocument> orders = await response.ReadAsync<List<OrderSummaryDocument>>();

        OrderSummaryDocument history = orders.Single(order => order.WebOrderNumber == "W-000990");
        history.Status.ShouldBe("Invoiced");
        history.PoNumber.ShouldBe("HL-2026-1147");
        history.Source.ShouldBe("web");
        history.Total.ShouldBe(213.58m);
    }

    [Fact]
    public async Task The_history_order_has_the_three_lines_at_contract_prices()
    {
        using HttpClient buyer = await factory.SignedInAsync("buyer@hometown.demo");

        OrderDocument order = await buyer.GetOrderAsync("W-000990");

        order.JobName.ShouldBe("Maple Street remodel");
        order.ShipTo.Id.ShouldBe("HOMETOWN-YARD");
        order.Lines.Select(line => (line.ProductId, line.Uom, line.Qty, line.UnitPrice)).ShouldBe(
        [
            ("TRIMBD-1X4-WH", "EA", 10, 13.05m),
            ("SEALANT-CLR", "EA", 6, 8.82m),
            ("CASING-2-PINE", "EA", 4, 7.54m),
        ]);
        order.Timeline.Select(step => step.Step).ShouldBe(["Queued", "Submitted", "Shipped", "Invoiced"]);
        order.Shipment.ShouldNotBeNull().Carrier.ShouldBe("DMFL");
        order.Invoice.ShouldNotBeNull().Amount.ShouldBe(213.58m);
        order.ErpOrderNumber.ShouldNotBeNull();
    }

    [Fact]
    public async Task Another_customer_cannot_read_the_history_order()
    {
        using HttpClient lakeside = await factory.SignedInAsync("buyer@lakeside.demo");

        using HttpResponseMessage response = await lakeside.GetAsync(new Uri("/api/v1/orders/W-000990", UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task The_first_live_order_after_seeding_is_still_W_000001()
    {
        using HttpClient ops = await factory.SignedInOpsAsync();
        (await ops.PostAsync(new Uri("/api/v1/ops/reset", UriKind.Relative), content: null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        using HttpClient buyer = await factory.SignedInAsync("buyer@hometown.demo");
        await buyer.AddLineAsync("LAP-8-PINE");

        OrderSubmittedDocument first = await buyer.SubmitOkAsync("history-first-0001", new { poNumber = "PO-HIST-1" });

        first.WebOrderNumber.ShouldBe("W-000001");
    }

    [Fact]
    public async Task Reset_restores_the_history_order_and_counts_it()
    {
        using HttpClient ops = await factory.SignedInOpsAsync();

        using HttpResponseMessage reset = await ops.PostAsync(new Uri("/api/v1/ops/reset", UriKind.Relative), content: null, Ct);

        (await reset.ReadAsync<ResetResultDocument>()).Counts["orders"].ShouldBe(1);
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Orders.CountAsync(order => order.Id == -1 && order.WebOrderNumber == "W-000990", Ct)).ShouldBe(1);
        (await db.OrderLines.CountAsync(line => line.OrderId == -1, Ct)).ShouldBe(3);
        (await db.OrderEvents.CountAsync(orderEvent => orderEvent.OrderId == -1, Ct)).ShouldBe(4);
    }
}
