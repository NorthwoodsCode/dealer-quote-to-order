using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Domain.Orders;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

/// <summary>Builds orders and outbox rows straight in the database for tests that drive the dispatcher directly.</summary>
public static class OutboxTestData
{
    private static int sequence = 800_000;

    /// <summary>A line of a lap siding order.</summary>
    public static OrderLineEntity Line(int number, string productId = "LAP-8-PINE", int qty = 2) => new()
    {
        LineNumber = number,
        ProductId = productId,
        ProductName = "Lap siding",
        Uom = "EA",
        Qty = qty,
        UnitPrice = 16.93m,
        ExtendedPrice = 16.93m * qty,
    };

    /// <summary>Stores a queued HOMETOWN order with the lines and a pending outbox row; returns their ids and the web order number.</summary>
    public static async Task<(int OrderId, int OutboxId, string WebOrderNumber)> StoreAsync(AsyncServiceScope scope, params OrderLineEntity[] lines)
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
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        OutboxMessageEntity message = new()
        {
            OrderId = order.Id,
            Kind = OutboxMessageEntity.SubmitOrderKind,
            Status = OutboxStatus.Pending,
            CreatedAt = DateTimeOffset.UtcNow,
            TraceId = System.Diagnostics.ActivityTraceId.CreateRandom().ToString(),
        };
        db.Outbox.Add(message);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return (order.Id, message.Id, order.WebOrderNumber);
    }
}
