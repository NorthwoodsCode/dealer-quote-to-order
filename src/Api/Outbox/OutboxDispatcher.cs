using System.Diagnostics;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Api.Erp;
using DealerQuoteToOrder.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Outbox;

/// <summary>Where an order stands after a dispatch attempt.</summary>
/// <param name="Status">The order status.</param>
/// <param name="ErpOrderNumber">The ERP order number once confirmed.</param>
public sealed record DispatchOutcome(OrderStatus Status, string? ErpOrderNumber);

/// <summary>
/// Delivers an order to the ERP in stages, saving after each stage so a later attempt resumes where this one stopped:
/// batch head, one batch line at a time, then Confirm. The <c>ConfirmSent</c> flag is saved before Confirm is sent,
/// because after that call the outcome is unknown and the step must never be repeated blindly.
/// </summary>
public sealed class OutboxDispatcher(AppDbContext db, IErpClient erp, TimeProvider clock, ILogger<OutboxDispatcher> logger)
{
    private const string Warehouse = "WI1";
    private const string Currency = "USD";
    private const int MaxErrorLength = 500;

    /// <summary>Runs one dispatch attempt for an outbox row; a finished row is left alone.</summary>
    public async Task<DispatchOutcome> DispatchAsync(int outboxId, CancellationToken cancellationToken)
    {
        OutboxMessageEntity message = await db.Outbox.SingleAsync(row => row.Id == outboxId, cancellationToken);
        OrderEntity order = await db.Orders.Include(o => o.Lines).Include(o => o.Events).SingleAsync(o => o.Id == message.OrderId, cancellationToken);
        if (message.Status is OutboxStatus.Done or OutboxStatus.Failed)
        {
            return new DispatchOutcome(order.Status, order.ErpOrderNumber);
        }

        message.Status = OutboxStatus.Dispatching;
        message.LastAttemptAt = clock.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken);

        try
        {
            await DeliverAsync(order, message, cancellationToken);
        }
        catch (ErpUnavailableException exception)
        {
            logger.LogWarning(exception, "Dispatch of order {WebOrderNumber} is pending: the ERP is unavailable", order.WebOrderNumber);
            message.Status = OutboxStatus.Pending;
            message.Attempts++;
            message.LastError = Truncate(exception.Message);
            AddEvent(order, "DispatchPending", "ERP unavailable; dispatch pending");
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (ErpBusinessException exception)
        {
            logger.LogError(exception, "The ERP rejected order {WebOrderNumber} with {Code}", order.WebOrderNumber, exception.Code);
            message.Status = OutboxStatus.Failed;
            message.LastError = Truncate($"{exception.Code}: {exception.Message}");
            order.Status = OrderStatus.DeadLettered;
            AddEvent(order, "DeadLettered", $"The ERP rejected the order ({exception.Code}): {exception.Message}");
            await db.SaveChangesAsync(cancellationToken);
        }

        return new DispatchOutcome(order.Status, order.ErpOrderNumber);
    }

    private static string Truncate(string text) => text.Length <= MaxErrorLength ? text : text[..MaxErrorLength];

    private async Task DeliverAsync(OrderEntity order, OutboxMessageEntity message, CancellationToken cancellationToken)
    {
        if (order.ErpBatchNumber is null)
        {
            order.ErpBatchNumber = await erp.AddBatchHeadAsync(
                new ErpBatchHead(order.CustomerId, order.WebOrderNumber, order.PoNumber, order.JobName, order.ShipToId, Warehouse, Currency),
                cancellationToken);
            AddEvent(order, "AddBatchHead", $"Batch {order.ErpBatchNumber} created in the ERP");
            await db.SaveChangesAsync(cancellationToken);
        }

        foreach (OrderLineEntity line in order.Lines.Where(candidate => candidate.ErpLineNumber is null).OrderBy(candidate => candidate.LineNumber))
        {
            line.ErpLineNumber = await erp.AddBatchLineAsync(
                order.ErpBatchNumber,
                new ErpBatchLine(line.ProductId, line.Qty, line.Uom, line.UnitPrice, line.ProductName, $"{order.WebOrderNumber}/{line.LineNumber}"),
                cancellationToken);
            AddEvent(order, "AddBatchLine", $"Line {line.LineNumber} added to batch {order.ErpBatchNumber} as ERP line {line.ErpLineNumber}");
            await db.SaveChangesAsync(cancellationToken);
        }

        if (message.ConfirmSent)
        {
            message.Status = OutboxStatus.Pending;
            AddEvent(order, "Confirm", "Confirm was already sent and its outcome is unknown; it is not repeated");
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        message.ConfirmSent = true;
        await db.SaveChangesAsync(cancellationToken);

        order.ErpOrderNumber = await erp.ConfirmAsync(order.ErpBatchNumber, cancellationToken);
        order.Status = OrderStatus.Submitted;
        message.Status = OutboxStatus.Done;
        message.LastError = null;
        AddEvent(order, "Confirm", $"ERP order {order.ErpOrderNumber} confirmed");
        await db.SaveChangesAsync(cancellationToken);
    }

    private void AddEvent(OrderEntity order, string step, string message) =>
        order.Events.Add(new OrderEventEntity
        {
            At = clock.GetUtcNow(),
            Step = step,
            Message = message,
            TraceId = Activity.Current?.TraceId.ToString(),
        });
}
