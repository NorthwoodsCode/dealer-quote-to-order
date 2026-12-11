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

    /// <summary>
    /// Runs one dispatch attempt for an outbox row; a finished or dead-lettered row is left alone. The claim is a conditional
    /// update on the status and last attempt time that were read, so two hosts never hold the same row. A cancelled attempt
    /// puts the row back to <c>Pending</c> with its recorded progress before the cancellation propagates.
    /// </summary>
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
        catch (OperationCanceledException)
        {
            logger.LogInformation("Dispatch of order {WebOrderNumber} was cancelled; the row is released for the next attempt", order.WebOrderNumber);
            message.Status = OutboxStatus.Pending;
            await db.SaveChangesAsync(CancellationToken.None);
            throw;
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

        DateTimeOffset? seenAttempt = message.LastAttemptAt;
        int claimed = await db.Outbox
            .Where(row => row.Id == message.Id && row.Status == seen && row.LastAttemptAt == seenAttempt)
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
        bool naive = demoMode.NaiveRetry && (message.Attempts > 0 || message.Step != OutboxStep.None);
        if (naive)
        {
            ForgetProgress(order, message);
        }

        string? batch = message.ErpBatchNumber ?? order.ErpBatchNumber;
        bool createdNow = false;
        if (batch is null && !demoMode.NaiveRetry)
        {
            (batch, string? alreadyConfirmed) = await FindBatchByReferenceAsync(order, message, cancellationToken);
            if (alreadyConfirmed is not null)
            {
                await FinishAsync(order, message, alreadyConfirmed, "adopted from the ERP", cancellationToken);
                return;
            }
        }

        if (batch is null)
        {
            batch = await CreateBatchAsync(order, message, cancellationToken);
            createdNow = true;
        }

        message.ErpBatchNumber = batch;
        await AddMissingLinesAsync(order, batch, lookUpFirst: !createdNow && !naive, cancellationToken);

        if (message.Step >= OutboxStep.ConfirmSent && !naive)
        {
            ErpBatchStatus status = await erp.GetBatchHeadAsync(batch, cancellationToken);
            if (status.IsConfirmed)
            {
                await FinishAsync(order, message, status.ConfirmedOrderNumber!, "found already confirmed after an unknown Confirm outcome", cancellationToken);
                return;
            }
        }

        message.Step = OutboxStep.LinesAdded;
        await db.SaveChangesAsync(cancellationToken);
        message.Step = OutboxStep.ConfirmSent;
        await db.SaveChangesAsync(cancellationToken);

        string confirmed = await erp.ConfirmAsync(batch, cancellationToken);
        await FinishAsync(order, message, confirmed, "confirmed", cancellationToken);
    }

    private async Task<(string? OpenBatch, string? ConfirmedOrderNumber)> FindBatchByReferenceAsync(OrderEntity order, OutboxMessageEntity message, CancellationToken cancellationToken)
    {
        IReadOnlyList<ErpBatchStatus> found = await erp.ListBatchHeadsByReferenceAsync(order.WebOrderNumber, cancellationToken);
        ErpBatchStatus? confirmed = found.FirstOrDefault(candidate => candidate.IsConfirmed);
        if (confirmed is not null)
        {
            order.ErpBatchNumber = confirmed.BatchNumber;
            message.ErpBatchNumber = confirmed.BatchNumber;
            return (confirmed.BatchNumber, confirmed.ConfirmedOrderNumber);
        }

        ErpBatchStatus? open = found.FirstOrDefault();
        if (open is null)
        {
            return (null, null);
        }

        order.ErpBatchNumber = open.BatchNumber;
        message.ErpBatchNumber = open.BatchNumber;
        message.Step = OutboxStep.HeadCreated;
        AddEvent(order, "AdoptBatch", $"Batch {open.BatchNumber} already exists in the ERP for {order.WebOrderNumber}; continuing it");
        await db.SaveChangesAsync(cancellationToken);
        return (open.BatchNumber, null);
    }

    private async Task AddMissingLinesAsync(OrderEntity order, string batch, bool lookUpFirst, CancellationToken cancellationToken)
    {
        List<OrderLineEntity> missing = [.. order.Lines.Where(candidate => candidate.ErpLineNumber is null).OrderBy(candidate => candidate.LineNumber)];
        if (missing.Count > 0 && lookUpFirst)
        {
            IReadOnlyList<ErpBatchLineRef> stored = await erp.ListBatchLinesAsync(batch, cancellationToken);
            foreach (OrderLineEntity line in missing)
            {
                ErpBatchLineRef? match = stored.FirstOrDefault(candidate => candidate.Reference == LineReference(order, line));
                if (match is not null)
                {
                    line.ErpLineNumber = match.LineNumber;
                    AddEvent(order, "AdoptLine", $"Line {line.LineNumber} was already on batch {batch} as ERP line {match.LineNumber}");
                }
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        foreach (OrderLineEntity line in missing.Where(candidate => candidate.ErpLineNumber is null))
        {
            line.ErpLineNumber = await erp.AddBatchLineAsync(
                batch,
                new ErpBatchLine(line.ProductId, line.Qty, line.Uom, line.UnitPrice, line.ProductName, LineReference(order, line)),
                cancellationToken);
            AddEvent(order, "AddBatchLine", $"Line {line.LineNumber} added to batch {batch} as ERP line {line.ErpLineNumber}");
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private static string LineReference(OrderEntity order, OrderLineEntity line) => $"{order.WebOrderNumber}/{line.LineNumber}";

    private async Task FinishAsync(OrderEntity order, OutboxMessageEntity message, string erpOrderNumber, string how, CancellationToken cancellationToken)
    {
        order.ErpOrderNumber = erpOrderNumber;
        order.Status = OrderStatus.Submitted;
        message.Status = OutboxStatus.Done;
        message.Step = OutboxStep.Confirmed;
        message.NextAttemptAt = null;
        message.LastError = null;
        AddEvent(order, "Confirm", $"ERP order {erpOrderNumber} {how}");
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
