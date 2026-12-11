using System.Diagnostics;
using System.Globalization;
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
/// Delivers one outbox row to the ERP in steps, saving after each step so a later attempt resumes where this one stopped:
/// batch head, one batch line at a time, then Confirm. A failed attempt backs off and, after the configured number of
/// attempts, dead-letters the row.
/// </summary>
public sealed class OutboxDispatcher(
    AppDbContext db,
    IErpClient erp,
    TimeProvider clock,
    OutboxOptions options,
    DemoMode demoMode,
    ILogger<OutboxDispatcher> logger)
{
    private const string Warehouse = ErpDefaults.Warehouse;
    private const string Currency = ErpDefaults.Currency;
    private const int MaxErrorLength = 500;

    /// <summary>Runs one dispatch attempt for an outbox row; a finished or dead-lettered row is left alone.</summary>
    public async Task<DispatchOutcome> DispatchAsync(int outboxId, CancellationToken cancellationToken)
    {
        OutboxMessageEntity message = await db.Outbox.SingleAsync(row => row.Id == outboxId, cancellationToken);
        OrderEntity order = await db.Orders.Include(o => o.Lines).Include(o => o.Events).SingleAsync(o => o.Id == message.OrderId, cancellationToken);
        if (!await ClaimAsync(message, cancellationToken))
        {
            return new DispatchOutcome(order.Status, order.ErpOrderNumber);
        }

        using Activity activity = StartActivity(message, order);
        try
        {
            await DeliverAsync(order, message, cancellationToken);
        }
        catch (ErpUnavailableException exception)
        {
            await RecordFailureAsync(order, message, exception, cancellationToken);
        }
        catch (ErpBusinessException exception)
        {
            logger.LogError(exception, "The ERP rejected order {WebOrderNumber} with {Code}", order.WebOrderNumber, exception.Code);
            message.Status = OutboxStatus.Failed;
            message.NextAttemptAt = null;
            message.LastError = Truncate($"{exception.Code}: {exception.Message}");
            order.Status = OrderStatus.DeadLettered;
            AddEvent(order, "DeadLettered", $"The ERP rejected the order ({exception.Code}): {exception.Message}");
            await db.SaveChangesAsync(cancellationToken);
        }

        return new DispatchOutcome(order.Status, order.ErpOrderNumber);
    }

    private static string Truncate(string text) => text.Length <= MaxErrorLength ? text : text[..MaxErrorLength];

    private static Activity StartActivity(OutboxMessageEntity message, OrderEntity order)
    {
        Activity activity = new("outbox.dispatch");
        if (message.TraceId is { Length: 32 } traceId && traceId.All(char.IsAsciiHexDigitLower))
        {
            activity.SetParentId(ActivityTraceId.CreateFromString(traceId), ActivitySpanId.CreateRandom(), ActivityTraceFlags.Recorded);
        }

        activity.AddBaggage(IntegrationLogHandler.OrderBaggage, order.WebOrderNumber);
        return activity.Start();
    }

    private async Task<bool> ClaimAsync(OutboxMessageEntity message, CancellationToken cancellationToken)
    {
        DateTimeOffset now = clock.GetUtcNow();
        OutboxStatus seen = message.Status;
        if (seen is OutboxStatus.Done or OutboxStatus.Failed)
        {
            return false;
        }

        if (seen == OutboxStatus.Dispatching && message.LastAttemptAt is { } last && now - last < options.StaleLock)
        {
            return false;
        }

        int claimed = await db.Outbox
            .Where(row => row.Id == message.Id && row.Status == seen)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.Status, OutboxStatus.Dispatching).SetProperty(row => row.LastAttemptAt, now), cancellationToken);
        if (claimed == 0)
        {
            return false;
        }

        await db.Entry(message).ReloadAsync(cancellationToken);
        return true;
    }

    private async Task RecordFailureAsync(OrderEntity order, OutboxMessageEntity message, ErpUnavailableException exception, CancellationToken cancellationToken)
    {
        message.Attempts++;
        message.LastError = Truncate(exception.Message);
        if (message.Attempts >= options.MaxAttempts)
        {
            logger.LogError(exception, "Order {WebOrderNumber} is dead-lettered after {Attempts} attempts", order.WebOrderNumber, message.Attempts);
            message.Status = OutboxStatus.Failed;
            message.NextAttemptAt = null;
            order.Status = OrderStatus.DeadLettered;
            AddEvent(order, "DeadLettered", $"Gave up after {message.Attempts} attempts: {exception.Message}");
        }
        else
        {
            DateTimeOffset next = clock.GetUtcNow() + options.DelayFor(message.Attempts, Random.Shared.NextDouble());
            logger.LogWarning(exception, "Dispatch of order {WebOrderNumber} is pending: the ERP is unavailable", order.WebOrderNumber);
            message.Status = OutboxStatus.Pending;
            message.NextAttemptAt = next;
            AddEvent(
                order,
                "DispatchPending",
                string.Create(CultureInfo.InvariantCulture, $"Attempt {message.Attempts} of {options.MaxAttempts} failed: {exception.Message} Next try at {next:HH:mm:ss} UTC."));
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task DeliverAsync(OrderEntity order, OutboxMessageEntity message, CancellationToken cancellationToken)
    {
        if (demoMode.NaiveRetry && message.Attempts > 0)
        {
            ForgetProgress(order, message);
        }

        string batch = message.ErpBatchNumber ?? order.ErpBatchNumber ?? await CreateBatchAsync(order, message, cancellationToken);
        message.ErpBatchNumber = batch;

        foreach (OrderLineEntity line in order.Lines.Where(candidate => candidate.ErpLineNumber is null).OrderBy(candidate => candidate.LineNumber))
        {
            line.ErpLineNumber = await erp.AddBatchLineAsync(
                batch,
                new ErpBatchLine(line.ProductId, line.Qty, line.Uom, line.UnitPrice, line.ProductName, $"{order.WebOrderNumber}/{line.LineNumber}"),
                cancellationToken);
            AddEvent(order, "AddBatchLine", $"Line {line.LineNumber} added to batch {batch} as ERP line {line.ErpLineNumber}");
            await db.SaveChangesAsync(cancellationToken);
        }

        if (message.Step >= OutboxStep.ConfirmSent)
        {
            throw new ErpUnavailableException("The outcome of Confirm is unknown and it is not repeated.");
        }

        message.Step = OutboxStep.LinesAdded;
        await db.SaveChangesAsync(cancellationToken);
        message.Step = OutboxStep.ConfirmSent;
        await db.SaveChangesAsync(cancellationToken);

        order.ErpOrderNumber = await erp.ConfirmAsync(batch, cancellationToken);
        order.Status = OrderStatus.Submitted;
        message.Status = OutboxStatus.Done;
        message.Step = OutboxStep.Confirmed;
        message.NextAttemptAt = null;
        message.LastError = null;
        AddEvent(order, "Confirm", $"ERP order {order.ErpOrderNumber} confirmed");
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<string> CreateBatchAsync(OrderEntity order, OutboxMessageEntity message, CancellationToken cancellationToken)
    {
        string batch = await erp.AddBatchHeadAsync(
            new ErpBatchHead(order.CustomerId, order.WebOrderNumber, order.PoNumber, order.JobName, order.ShipToId, Warehouse, Currency),
            cancellationToken);
        order.ErpBatchNumber = batch;
        message.ErpBatchNumber = batch;
        message.Step = OutboxStep.HeadCreated;
        AddEvent(order, "AddBatchHead", $"Batch {batch} created in the ERP");
        await db.SaveChangesAsync(cancellationToken);
        return batch;
    }

    private void ForgetProgress(OrderEntity order, OutboxMessageEntity message)
    {
        order.ErpBatchNumber = null;
        message.ErpBatchNumber = null;
        message.Step = OutboxStep.None;
        foreach (OrderLineEntity line in order.Lines)
        {
            line.ErpLineNumber = null;
        }

        AddEvent(order, "NaiveRetry", "NaiveRetry: restarting from AddBatchHead");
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
