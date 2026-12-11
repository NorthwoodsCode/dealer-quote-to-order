using System.Net;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using DealerQuoteToOrder.Api.IntegrationTests.MockErp;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Outbox;

/// <summary>Gate G2 and the behaviour around it: the submit answers at once and a background dispatcher delivers the order.</summary>
public sealed class BackgroundDispatchTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<OutboxMessageEntity> WaitForOutboxAsync(IServiceProvider services, string webOrderNumber, Func<OutboxMessageEntity, bool> done)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddSeconds(10);
        while (true)
        {
            await using AsyncServiceScope scope = services.CreateAsyncScope();
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            int orderId = await db.Orders.AsNoTracking().Where(order => order.WebOrderNumber == webOrderNumber).Select(order => order.Id).SingleAsync(Ct);
            OutboxMessageEntity row = await db.Outbox.AsNoTracking().SingleAsync(message => message.OrderId == orderId, Ct);
            if (done(row) || DateTimeOffset.UtcNow > deadline)
            {
                return row;
            }

            await Task.Delay(25, Ct);
        }
    }

    [Fact]
    public async Task G2_With_the_ERP_down_the_submit_is_202_Queued_and_after_the_ERP_returns_the_order_is_Submitted_exactly_once()
    {
        factory.Dispatcher.Paused = true;
        using WebApplicationFactory<ApiAssembly> host = factory.WithSettings(("Outbox:MaxAttempts", "50"), ("Outbox:MaxDelayMs", "100"));
        using HttpClient client = host.CreateClient();
        using HttpResponseMessage signIn = await client.SignInAsync("buyer@hometown.demo");
        signIn.StatusCode.ShouldBe(HttpStatusCode.Created);
        await client.EmptyCartAsync();
        await client.AddLineAsync("LAP-8-PINE", qty: 3);
        using HttpResponseMessage warm = await client.GetAsync(StorefrontClient.Cart, Ct);
        warm.StatusCode.ShouldBe(HttpStatusCode.OK);
        factory.ErpDown = true;
        OrderSubmittedDocument submitted;
        try
        {
            using HttpResponseMessage response = await client.SubmitAsync("g2-key-000001", new { poNumber = "PO-G2" });

            response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
            submitted = await response.ReadAsync<OrderSubmittedDocument>();
            submitted.Status.ShouldBe("Queued");
            submitted.ErpOrderNumber.ShouldBeNull();
            OutboxMessageEntity retrying = await WaitForOutboxAsync(host.Services, submitted.WebOrderNumber, row => row.Attempts >= 2);
            retrying.Attempts.ShouldBeGreaterThanOrEqualTo(2);
            retrying.Status.ShouldBeOneOf(OutboxStatus.Pending, OutboxStatus.Dispatching);
            (await client.GetOrderAsync(submitted.WebOrderNumber)).Status.ShouldBe("Queued");
        }
        finally
        {
            factory.ErpDown = false;
        }

        OrderDocument order = await client.WaitForOrderAsync(submitted.WebOrderNumber, "Submitted");
        factory.Dispatcher.Paused = false;

        order.ErpOrderNumber.ShouldNotBeNullOrWhiteSpace();
        order.Timeline.Select(step => step.Step).ShouldContain("DispatchPending");
        order.Timeline.Select(step => step.Step).Count(step => step == "Confirm").ShouldBe(1);
        using HttpClient erp = await factory.CreateErpClientAsync();
        OrdersSnapshotDocument snapshot = await erp.GetOrdersAsync();
        snapshot.Orders.Where(candidate => candidate.Cuor == submitted.WebOrderNumber).ShouldHaveSingleItem().Orno.ShouldBe(order.ErpOrderNumber);
        snapshot.Batches.Count(batch => batch.Cuor == submitted.WebOrderNumber).ShouldBe(1);
    }

    [Fact]
    public async Task A_double_submit_with_the_same_key_while_the_order_is_Queued_returns_the_same_order_and_creates_one_ERP_order()
    {
        factory.Dispatcher.Paused = true;
        try
        {
            using HttpClient client = await factory.SignedInAsync("buyer@lakeside.demo");
            await client.AddLineAsync("LAP-8-PINE", qty: 2);
            OrderSubmittedDocument first = await client.SubmitOkAsync("double-key-0001", new { poNumber = "PO-DBL", jobName = "Cabin" });
            await client.AddLineAsync("LAP-8-SLATE", qty: 1);

            using HttpResponseMessage again = await client.SubmitAsync("double-key-0001", new { poNumber = "PO-DBL", jobName = "Cabin" });
            OrderSubmittedDocument second = await again.ReadAsync<OrderSubmittedDocument>();

            again.StatusCode.ShouldBe(HttpStatusCode.Accepted);
            first.Status.ShouldBe("Queued");
            second.WebOrderNumber.ShouldBe(first.WebOrderNumber);
            second.Status.ShouldBe("Queued");
            factory.Dispatcher.Paused = false;
            factory.Dispatcher.Wake();
            await client.WaitForOrderAsync(first.WebOrderNumber, "Submitted");
            using HttpClient erp = await factory.CreateErpClientAsync();
            (await erp.GetOrdersAsync()).Orders.Count(order => order.Cuor == first.WebOrderNumber).ShouldBe(1);
            await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await db.Orders.CountAsync(order => order.IdempotencyKey == "double-key-0001", Ct)).ShouldBe(1);
        }
        finally
        {
            factory.Dispatcher.Paused = false;
        }
    }

    [Fact]
    public async Task A_row_left_Dispatching_by_a_dead_dispatcher_is_picked_up_after_the_stale_lock()
    {
        factory.Dispatcher.Paused = true;
        int outboxId;
        string webOrderNumber;
        await using (AsyncServiceScope scope = factory.Services.CreateAsyncScope())
        {
            (_, outboxId, webOrderNumber) = await OutboxTestData.StoreAsync(scope, OutboxTestData.Line(1));
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            OutboxMessageEntity row = await db.Outbox.SingleAsync(message => message.Id == outboxId, Ct);
            row.Status = OutboxStatus.Dispatching;
            row.LastAttemptAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(Ct);
        }

        factory.Dispatcher.Paused = false;
        factory.Dispatcher.Wake();
        await Task.Delay(300, Ct);
        await using (AsyncServiceScope scope = factory.Services.CreateAsyncScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await db.Outbox.AsNoTracking().SingleAsync(message => message.Id == outboxId, Ct)).Status.ShouldBe(OutboxStatus.Dispatching);
        }

        OutboxMessageEntity done = await WaitForOutboxAsync(factory.Services, webOrderNumber, row => row.Status == OutboxStatus.Done);
        done.Status.ShouldBe(OutboxStatus.Done);
        done.Step.ShouldBe(OutboxStep.Confirmed);
    }
}
