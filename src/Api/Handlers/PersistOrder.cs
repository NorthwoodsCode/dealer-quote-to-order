using System.Diagnostics;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Domain.Handlers;
using DealerQuoteToOrder.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace DealerQuoteToOrder.Api.Handlers;

/// <summary>
/// Step 800: stores the order, its lines and the first timeline event, assigns the web order number and empties the cart.
/// When an earlier step reported errors it returns without calling the next handler, which breaks the chain.
/// The writes run in a transaction that <see cref="EnqueueOutbox"/> commits together with the outbox row,
/// so an order never exists without its promise of delivery.
/// Inside that transaction it re-reads the cart's line ids and, when they differ from the ones that were priced,
/// reports a <c>cart</c> error instead of persisting, so a second submit on the same cart cannot store the same lines twice.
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

        IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(ct);
        if (await CartChangedAsync(parameter, ct))
        {
            await transaction.RollbackAsync(ct);
            result.Errors.Add("cart: The cart changed while the order was being submitted. Review it and submit again.");
            return result;
        }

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
        await db.Carts.Where(cart => cart.Id == cartId).ExecuteUpdateAsync(setters => setters.SetProperty(cart => cart.UpdatedAt, now).SetProperty(cart => cart.AgentPreparedAt, (DateTimeOffset?)null), ct);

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

    private async Task<bool> CartChangedAsync(SubmitOrderParameter parameter, CancellationToken ct)
    {
        Guid cartId = parameter.Cart.Id;
        if (!await db.Carts.AnyAsync(cart => cart.Id == cartId, ct))
        {
            return false;
        }

        List<Guid> stored = await db.CartLines.AsNoTracking().Where(line => line.CartId == cartId).Select(line => line.Id).ToListAsync(ct);
        return !stored.ToHashSet().SetEquals(parameter.Cart.Lines.Select(line => line.Id));
    }
}
