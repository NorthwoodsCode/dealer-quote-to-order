using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Api.Erp;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using DealerQuoteToOrder.Api.IntegrationTests.MockErp;
using DealerQuoteToOrder.Api.Outbox;
using DealerQuoteToOrder.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Outbox;

public sealed class OutboxDispatcherTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static int sequence = 800_000;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static OrderLineEntity Line(int number, string productId = "LAP-8-PINE", int qty = 2) => new()
    {
        LineNumber = number,
        ProductId = productId,
        ProductName = "Lap siding",
        Uom = "EA",
        Qty = qty,
        UnitPrice = 16.93m,
        ExtendedPrice = 16.93m * qty,
    };

    private async Task<(int OrderId, int OutboxId)> StoreAsync(AsyncServiceScope scope, params OrderLineEntity[] lines)
    {
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        OrderEntity order = new()
        {
            WebOrderNumber = WebOrderNumbers.Format(Interlocked.Increment(ref sequence)),
            CustomerId = "HOMETOWN",
            ShipToId = "HOMETOWN-YARD",
            PoNumber = "PO-D-1",
            JobName = "Barn",
            Source = OrderSource.Web,
            Status = OrderStatus.Queued,
            Currency = "USD",
            IdempotencyKey = "dispatch-" + Guid.NewGuid().ToString("N"),
            UserEmail = "buyer@hometown.demo",
            SubmittedAt = DateTimeOffset.UtcNow,
        };
        order.Lines.AddRange(lines);
        db.Orders.Add(order);
        await db.SaveChangesAsync(Ct);
        OutboxMessageEntity message = new() { OrderId = order.Id, Kind = OutboxMessageEntity.SubmitOrderKind, Status = OutboxStatus.Pending, CreatedAt = DateTimeOffset.UtcNow };
        db.Outbox.Add(message);
        await db.SaveChangesAsync(Ct);
        return (order.Id, message.Id);
    }

    [Fact]
    public async Task A_pending_order_is_delivered_head_lines_then_confirm_and_marked_done()
    {
        factory.ErpDown = false;
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        (int orderId, int outboxId) = await StoreAsync(scope, Line(1), Line(2, "LAP-8-SLATE", 1));

        DispatchOutcome outcome = await scope.ServiceProvider.GetRequiredService<OutboxDispatcher>().DispatchAsync(outboxId, Ct);

        outcome.Status.ShouldBe(OrderStatus.Submitted);
        outcome.ErpOrderNumber.ShouldNotBeNull();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        OrderEntity order = await db.Orders.Include(o => o.Lines).Include(o => o.Events).SingleAsync(o => o.Id == orderId, Ct);
        order.ErpBatchNumber.ShouldNotBeNull();
        order.Lines.Select(line => line.ErpLineNumber).ShouldBe(["1", "2"]);
        order.Events.Select(e => e.Step).ShouldBe(["AddBatchHead", "AddBatchLine", "AddBatchLine", "Confirm"]);
        OutboxMessageEntity message = await db.Outbox.SingleAsync(m => m.Id == outboxId, Ct);
        message.Status.ShouldBe(OutboxStatus.Done);
        message.ConfirmSent.ShouldBeTrue();
        message.LastAttemptAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task A_finished_row_is_not_dispatched_again()
    {
        factory.ErpDown = false;
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        (_, int outboxId) = await StoreAsync(scope, Line(1));
        OutboxDispatcher dispatcher = scope.ServiceProvider.GetRequiredService<OutboxDispatcher>();
        DispatchOutcome first = await dispatcher.DispatchAsync(outboxId, Ct);
        using HttpClient erp = await factory.CreateErpClientAsync();
        int confirmedBefore = (await erp.GetOrdersAsync()).Orders.Count;

        DispatchOutcome second = await dispatcher.DispatchAsync(outboxId, Ct);

        second.ErpOrderNumber.ShouldBe(first.ErpOrderNumber);
        (await erp.GetOrdersAsync()).Orders.Count.ShouldBe(confirmedBefore);
    }

    [Fact]
    public async Task An_attempt_that_stopped_after_the_first_line_resumes_with_the_second_without_repeating_the_head()
    {
        factory.ErpDown = false;
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        IErpClient erp = scope.ServiceProvider.GetRequiredService<IErpClient>();
        (int orderId, int outboxId) = await StoreAsync(scope, Line(1), Line(2, "LAP-8-SLATE", 1));
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        OrderEntity order = await db.Orders.Include(o => o.Lines).SingleAsync(o => o.Id == orderId, Ct);
        order.ErpBatchNumber = await erp.AddBatchHeadAsync(new ErpBatchHead("HOMETOWN", order.WebOrderNumber, "PO-D-1", "Barn", "HOMETOWN-YARD", "WI1", "USD"), Ct);
        order.Lines.Single(line => line.LineNumber == 1).ErpLineNumber = await erp.AddBatchLineAsync(order.ErpBatchNumber, new ErpBatchLine("LAP-8-PINE", 2, "EA", 16.93m, "Lap siding", order.WebOrderNumber + "/1"), Ct);
        await db.SaveChangesAsync(Ct);
        using HttpClient inspector = await factory.CreateErpClientAsync();
        int batchesBefore = (await inspector.GetOrdersAsync()).Batches.Count;

        DispatchOutcome outcome = await scope.ServiceProvider.GetRequiredService<OutboxDispatcher>().DispatchAsync(outboxId, Ct);

        outcome.Status.ShouldBe(OrderStatus.Submitted);
        OrdersSnapshotDocument snapshot = await inspector.GetOrdersAsync();
        snapshot.Batches.Count.ShouldBe(batchesBefore);
        snapshot.Batches.Single(batch => batch.Orno == order.ErpBatchNumber).Lines.Select(line => line.Itno).ShouldBe(["LAP-8-PINE", "LAP-8-SLATE"]);
    }

    [Fact]
    public async Task An_outage_leaves_the_row_pending_and_the_next_attempt_completes_it()
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        (int orderId, int outboxId) = await StoreAsync(scope, Line(1));
        OutboxDispatcher dispatcher = scope.ServiceProvider.GetRequiredService<OutboxDispatcher>();
        factory.ErpDown = true;
        DispatchOutcome failed;
        try
        {
            failed = await dispatcher.DispatchAsync(outboxId, Ct);
        }
        finally
        {
            factory.ErpDown = false;
        }

        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        failed.Status.ShouldBe(OrderStatus.Queued);
        (await db.Outbox.SingleAsync(m => m.Id == outboxId, Ct)).Status.ShouldBe(OutboxStatus.Pending);

        DispatchOutcome retried = await dispatcher.DispatchAsync(outboxId, Ct);

        retried.Status.ShouldBe(OrderStatus.Submitted);
        OutboxMessageEntity message = await db.Outbox.SingleAsync(m => m.Id == outboxId, Ct);
        message.Status.ShouldBe(OutboxStatus.Done);
        message.Attempts.ShouldBe(1);
        (await db.OrderEvents.Where(e => e.OrderId == orderId).Select(e => e.Message).ToListAsync(Ct)).ShouldContain("ERP unavailable; dispatch pending");
    }

    [Fact]
    public async Task A_business_rejection_dead_letters_the_order_and_fails_the_row()
    {
        factory.ErpDown = false;
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        (int orderId, int outboxId) = await StoreAsync(scope);

        DispatchOutcome outcome = await scope.ServiceProvider.GetRequiredService<OutboxDispatcher>().DispatchAsync(outboxId, Ct);

        outcome.Status.ShouldBe(OrderStatus.DeadLettered);
        outcome.ErpOrderNumber.ShouldBeNull();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        OutboxMessageEntity message = await db.Outbox.SingleAsync(m => m.Id == outboxId, Ct);
        message.Status.ShouldBe(OutboxStatus.Failed);
        message.LastError.ShouldNotBeNull().ShouldContain("EMPTY_BATCH");
        OrderEventEntity last = await db.OrderEvents.Where(e => e.OrderId == orderId).OrderByDescending(e => e.Id).FirstAsync(Ct);
        last.Step.ShouldBe("DeadLettered");
        last.Message.ShouldContain("has no lines");
    }

    [Fact]
    public async Task Confirm_is_never_repeated_once_it_was_marked_sent()
    {
        factory.ErpDown = false;
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        (int orderId, int outboxId) = await StoreAsync(scope, Line(1));
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Outbox.SingleAsync(m => m.Id == outboxId, Ct)).ConfirmSent = true;
        await db.SaveChangesAsync(Ct);
        using HttpClient erp = await factory.CreateErpClientAsync();
        int confirmedBefore = (await erp.GetOrdersAsync()).Orders.Count;

        DispatchOutcome outcome = await scope.ServiceProvider.GetRequiredService<OutboxDispatcher>().DispatchAsync(outboxId, Ct);

        outcome.Status.ShouldBe(OrderStatus.Queued);
        (await erp.GetOrdersAsync()).Orders.Count.ShouldBe(confirmedBefore);
        (await db.Outbox.SingleAsync(m => m.Id == outboxId, Ct)).Status.ShouldBe(OutboxStatus.Pending);
        (await db.OrderEvents.Where(e => e.OrderId == orderId).Select(e => e.Message).ToListAsync(Ct)).ShouldContain(message => message.Contains("already sent", StringComparison.Ordinal));
    }
}
