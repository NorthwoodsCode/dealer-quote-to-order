using System.Net;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using DealerQuoteToOrder.Api.IntegrationTests.MockErp;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Orders;

public sealed class ResetClearsOrdersTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Reset_clears_carts_orders_outbox_caches_and_the_ERP_batches_and_numbering_restarts()
    {
        using HttpClient buyer = await factory.SignedInAsync("buyer@hometown.demo");
        await buyer.AddLineAsync("LAP-8-PINE", qty: 2);
        OrderSubmittedDocument first = await buyer.SubmitOkAsync("reset-key-0001", new { poNumber = "PO-RESET-1" });
        OrderDocument firstOrder = await buyer.WaitForOrderAsync(first.WebOrderNumber, "Submitted");
        await buyer.AddLineAsync("LAP-8-SLATE", qty: 1);
        using HttpClient erp = await factory.CreateErpClientAsync();
        (await erp.GetOrdersAsync()).Orders.ShouldNotBeEmpty();
        using HttpClient ops = await factory.SignedInOpsAsync();

        using HttpResponseMessage reset = await ops.PostAsync(new Uri("/api/v1/ops/reset", UriKind.Relative), content: null, Ct);

        reset.StatusCode.ShouldBe(HttpStatusCode.OK);
        ResetResultDocument result = await reset.ReadAsync<ResetResultDocument>();
        result.Counts["orders"].ShouldBe(0);
        result.Counts["carts"].ShouldBe(0);
        result.Counts["outbox"].ShouldBe(0);
        result.Counts["products"].ShouldBe(61);
        OrdersSnapshotDocument snapshot = await erp.GetOrdersAsync();
        snapshot.Batches.ShouldBeEmpty();
        snapshot.Orders.ShouldBeEmpty();
        await using (AsyncServiceScope scope = factory.Services.CreateAsyncScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await db.CartLines.CountAsync(Ct)).ShouldBe(0);
            (await db.OrderLines.CountAsync(Ct)).ShouldBe(0);
            (await db.OrderEvents.CountAsync(Ct)).ShouldBe(0);
            (await db.PriceCache.CountAsync(row => row.Qty != 1, Ct)).ShouldBe(0);
            (await db.PriceCache.CountAsync(Ct)).ShouldBe(result.Counts["priceCache"]);
            (await db.InventoryCache.CountAsync(Ct)).ShouldBe(result.Counts["inventoryCache"]);
        }

        using HttpClient again = await factory.SignedInAsync("buyer@hometown.demo");
        await again.AddLineAsync("LAP-8-PINE");
        OrderSubmittedDocument next = await again.SubmitOkAsync("reset-key-0002", new { poNumber = "PO-RESET-2" });
        next.WebOrderNumber.ShouldBe(first.WebOrderNumber);
        (await again.WaitForOrderAsync(next.WebOrderNumber, "Submitted")).ErpOrderNumber.ShouldBe(firstOrder.ErpOrderNumber);
    }

    [Fact]
    public async Task Reset_still_succeeds_when_the_ERP_mock_is_unreachable()
    {
        using HttpClient ops = await factory.SignedInOpsAsync();
        factory.ErpDown = true;
        try
        {
            using HttpResponseMessage reset = await ops.PostAsync(new Uri("/api/v1/ops/reset", UriKind.Relative), content: null, Ct);

            reset.StatusCode.ShouldBe(HttpStatusCode.OK);
            ResetResultDocument result = await reset.ReadAsync<ResetResultDocument>();
            result.Counts["priceCache"].ShouldBe(0);
            result.Counts["inventoryCache"].ShouldBe(0);
        }
        finally
        {
            factory.ErpDown = false;
        }
    }
}
