using System.Diagnostics;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Domain.Handlers;
using DealerQuoteToOrder.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Handlers;

/// <summary>
/// Step 800: stores the order, its lines and the first timeline event, assigns the web order number and empties the cart.
/// When an earlier step reported errors it returns without calling the next handler, which breaks the chain.
/// The writes run in a transaction that <see cref="EnqueueOutbox"/> commits together with the outbox row,
/// so an order never exists without its promise of delivery.
/// </summary>
public sealed class PersistOrder(AppDbContext db, TimeProvider clock) : HandlerBase<SubmitOrderParameter, SubmitOrderResult>
{
    private const string Currency = "USD";

    /// <inheritdoc />
    public override int Order => 800;

    /// <inheritdoc />
    public override async Task<SubmitOrderResult> ExecuteAsync(SubmitOrderParameter parameter, SubmitOrderResult result, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        ArgumentNullException.ThrowIfNull(result);
        result.Timeline.Add(nameof(PersistOrder));

        if (result.Failed)
        {
            return result;
        }

        DateTimeOffset now = clock.GetUtcNow();
        string poNumber = parameter.PoNumber.Trim();
        string? jobName = string.IsNullOrWhiteSpace(parameter.JobName) ? null : parameter.JobName.Trim();
        string? notes = string.IsNullOrWhiteSpace(parameter.Notes) ? null : parameter.Notes.Trim();

        await db.Database.BeginTransactionAsync(ct);
        OrderEntity entity = new()
        {
            WebOrderNumber = "~" + Guid.NewGuid().ToString("N")[..7],
            CustomerId = parameter.CustomerId,
            ShipToId = parameter.ShipToId,
            PoNumber = poNumber,
            JobName = jobName,
            Notes = notes,
            Source = parameter.Source,
            Status = OrderStatus.Queued,
            Currency = Currency,
            IdempotencyKey = parameter.IdempotencyKey,
            UserEmail = parameter.UserEmail,
            SubmittedAt = now,
            PriceConfirmedAtDispatch = result.PriceConfirmedAtDispatch,
        };
        foreach (OrderLine line in result.PricedLines)
        {
            entity.Lines.Add(new OrderLineEntity
            {
                LineNumber = line.LineNumber,
                ProductId = line.ProductId,
                ProductName = line.ProductName,
                Uom = line.Uom,
                Qty = line.Qty,
                UnitPrice = line.UnitPrice,
                ExtendedPrice = line.ExtendedPrice,
                ConfigurationJson = line.Configuration is null ? null : JsonColumns.Write(line.Configuration),
            });
        }

        entity.Events.Add(new OrderEventEntity { At = now, Step = "Queued", Message = "Order accepted", TraceId = Activity.Current?.TraceId.ToString() });
        db.Orders.Add(entity);
        await db.SaveChangesAsync(ct);

        entity.WebOrderNumber = WebOrderNumbers.Format(entity.Id);
        await db.SaveChangesAsync(ct);

        Guid cartId = parameter.Cart.Id;
        await db.CartLines.Where(line => line.CartId == cartId).ExecuteDeleteAsync(ct);
        await db.Carts.Where(cart => cart.Id == cartId).ExecuteUpdateAsync(setters => setters.SetProperty(cart => cart.UpdatedAt, now), ct);

        result.Order = new Domain.Orders.Order(
            entity.WebOrderNumber,
            entity.CustomerId,
            entity.ShipToId,
            entity.PoNumber,
            entity.JobName,
            entity.Notes,
            entity.Source,
            entity.Status,
            result.PricedLines,
            entity.Currency,
            entity.IdempotencyKey,
            entity.SubmittedAt);
        return await NextAsync(parameter, result, ct);
    }
}
