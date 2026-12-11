using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using DealerQuoteToOrder.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Data;

public sealed class DataModelTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static int sequence = 900_000;

    private static OrderEntity NewOrder(string key, string customer = "HOMETOWN") => new()
    {
        WebOrderNumber = WebOrderNumbers.Format(Interlocked.Increment(ref sequence)),
        CustomerId = customer,
        ShipToId = "HOMETOWN-YARD",
        PoNumber = "PO-1",
        Source = OrderSource.Web,
        Status = OrderStatus.Queued,
        Currency = "USD",
        IdempotencyKey = key,
        UserEmail = "buyer@hometown.demo",
        SubmittedAt = DateTimeOffset.UtcNow,
    };

    [Fact]
    public async Task The_seed_includes_the_whole_catalog_with_its_units()
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        (await db.Products.CountAsync(Ct)).ShouldBe(64);
        ProductEntity pine = await db.Products.SingleAsync(product => product.Id == "LAP-8-PINE", Ct);
        ProductMapping.ToDomain(pine).Units.Select(unit => unit.Uom).ShouldBe(["EA", "PK", "CT"]);
    }

    [Fact]
    public async Task An_idempotency_key_is_unique_per_customer_only()
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Orders.Add(NewOrder("key-unique-1"));
        await db.SaveChangesAsync(Ct);

        db.Orders.Add(NewOrder("key-unique-1"));
        await Should.ThrowAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));

        db.ChangeTracker.Clear();
        db.Orders.Add(NewOrder("key-unique-1", "LAKESIDE"));
        await db.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task There_is_one_cart_per_customer()
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Carts.Add(new CartEntity { Id = Guid.NewGuid(), CustomerId = "BIGBOX", ShipToId = "BIGBOX-DC21", UpdatedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync(Ct);

        db.Carts.Add(new CartEntity { Id = Guid.NewGuid(), CustomerId = "BIGBOX", ShipToId = "BIGBOX-DC21", UpdatedAt = DateTimeOffset.UtcNow });

        await Should.ThrowAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Deleting_an_order_removes_its_lines_events_and_outbox_row()
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        OrderEntity order = NewOrder("key-cascade-1", "LAKESIDE");
        order.Lines.Add(new OrderLineEntity { LineNumber = 1, ProductId = "LAP-8-PINE", ProductName = "Lap", Uom = "EA", Qty = 1, UnitPrice = 1m, ExtendedPrice = 1m });
        order.Events.Add(new OrderEventEntity { At = DateTimeOffset.UtcNow, Step = "Queued", Message = "Order accepted" });
        db.Orders.Add(order);
        await db.SaveChangesAsync(Ct);
        db.Outbox.Add(new OutboxMessageEntity { OrderId = order.Id, Kind = OutboxMessageEntity.SubmitOrderKind, Status = OutboxStatus.Pending, CreatedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync(Ct);
        int id = order.Id;

        await db.Orders.Where(candidate => candidate.Id == id).ExecuteDeleteAsync(Ct);

        (await db.OrderLines.CountAsync(line => line.OrderId == id, Ct)).ShouldBe(0);
        (await db.OrderEvents.CountAsync(orderEvent => orderEvent.OrderId == id, Ct)).ShouldBe(0);
        (await db.Outbox.CountAsync(message => message.OrderId == id, Ct)).ShouldBe(0);
    }
}
