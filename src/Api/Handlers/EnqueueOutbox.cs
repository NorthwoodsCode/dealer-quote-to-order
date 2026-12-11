using System.Diagnostics;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Api.Outbox;
using DealerQuoteToOrder.Domain.Handlers;
using DealerQuoteToOrder.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Handlers;

/// <summary>
/// Step 900: writes the pending outbox row (carrying the submit's trace id), commits the transaction <see cref="PersistOrder"/> opened,
/// so the order, its lines, the emptied cart and the outbox row become visible together.
/// </summary>
public sealed class EnqueueOutbox(AppDbContext db, TimeProvider clock, IOutboxControl outbox) : HandlerBase<SubmitOrderParameter, SubmitOrderResult>
{
    /// <inheritdoc />
    public override int Order => 900;

    /// <inheritdoc />
    public override async Task<SubmitOrderResult> ExecuteAsync(SubmitOrderParameter parameter, SubmitOrderResult result, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        ArgumentNullException.ThrowIfNull(result);
        result.Timeline.Add(nameof(EnqueueOutbox));

        if (result.Order is not null)
        {
            string webOrderNumber = result.Order.WebOrderNumber;
            int orderId = await db.Orders.AsNoTracking().Where(order => order.WebOrderNumber == webOrderNumber).Select(order => order.Id).SingleAsync(ct);
            OutboxMessageEntity message = new()
            {
                OrderId = orderId,
                Kind = OutboxMessageEntity.SubmitOrderKind,
                Status = OutboxStatus.Pending,
                CreatedAt = clock.GetUtcNow(),
                TraceId = Activity.Current?.TraceId.ToString(),
            };
            db.Outbox.Add(message);
            await db.SaveChangesAsync(ct);
            if (db.Database.CurrentTransaction is { } transaction)
            {
                await transaction.CommitAsync(ct);
            }

            result.OutboxMessageId = message.Id;
            outbox.Wake();
        }

        return await NextAsync(parameter, result, ct);
    }
}
