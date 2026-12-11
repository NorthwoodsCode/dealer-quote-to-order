using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Api.Edi;
using DealerQuoteToOrder.Api.Erp;
using DealerQuoteToOrder.Api.Http;
using DealerQuoteToOrder.Api.Outbox;
using DealerQuoteToOrder.Api.Security;
using DealerQuoteToOrder.Domain.Orders;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace DealerQuoteToOrder.Api.Endpoints;

/// <summary>Ops console routes under <c>/api/v1/ops</c>.</summary>
public static partial class OpsEndpoints
{
    private const int DefaultLimit = 100;
    private const int MaxLimit = 500;
    private const int MaxTransactionLength = 40;
    private const int TraceIdLength = 32;


    /// <summary>Maps the ops routes; all require the ops role.</summary>
    public static IEndpointRouteBuilder MapOps(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapGroup("/api/v1/ops").RequireAuthorization(Policies.Ops);
        group.MapPost("/reset", ResetAsync).WithName("resetDemo");
        group.MapGet("/integration-log", ListIntegrationLogAsync).WithName("listIntegrationLog");
        group.MapGet("/outbox", ListOutboxAsync).WithName("listOutbox");
        group.MapPost("/outbox/{id:int}/retry", RetryOutboxAsync).WithName("retryOutbox");
        group.MapGet("/chaos", GetChaosAsync).WithName("getChaos");
        group.MapPut("/chaos", SetChaosAsync).WithName("setChaos");
        group.MapGet("/demo-mode", (DemoMode demo) => TypedResults.Ok(new DemoModeResponse(demo.NaiveRetry))).WithName("getDemoMode");
        group.MapPut("/demo-mode", SetDemoMode).WithName("setDemoMode");
        group.MapGet("/erp-orders", GetErpOrdersAsync).WithName("listErpOrders");
        group.MapPost("/erp-orders/{orderNo}/ship", ShipErpOrderAsync).WithName("shipErpOrder");
        group.MapOpsEdi();
        group.MapOpsAgent();
        return routes;
    }

    private static async Task<Ok<ResetResult>> ResetAsync(DatabaseSeeder seeder, CancellationToken cancellationToken)
    {
        ResetOutcome outcome = await seeder.ResetAsync(cancellationToken);
        return TypedResults.Ok(new ResetResult(outcome.ResetAt, outcome.DurationMs, outcome.Counts));
    }

    private static async Task<Results<Ok<List<IntegrationLogEntryResponse>>, ValidationProblem>> ListIntegrationLogAsync(
        string? traceId,
        string? transaction,
        string? outcome,
        string? webOrderNumber,
        int? limit,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        Dictionary<string, string[]> errors = [];
        if (traceId is not null && !(traceId.Length == TraceIdLength && traceId.All(char.IsAsciiHexDigitLower)))
        {
            errors["traceId"] = ["traceId must be 32 lower-case hex digits."];
        }

        if (transaction is { Length: > MaxTransactionLength })
        {
            errors["transaction"] = [$"transaction has at most {MaxTransactionLength} characters."];
        }

        if (outcome is not null && !IntegrationOutcomes.All.Contains(outcome))
        {
            errors["outcome"] = [$"outcome must be one of {string.Join(", ", IntegrationOutcomes.All)}."];
        }

        if (webOrderNumber is not null && !WebOrderNumbers.IsValid(webOrderNumber))
        {
            errors["webOrderNumber"] = ["webOrderNumber must look like W-000001."];
        }

        ValidateLimit(limit, errors);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        IQueryable<IntegrationLogEntity> query = db.IntegrationLog.AsNoTracking();
        if (traceId is not null)
        {
            query = query.Where(row => row.TraceId == traceId);
        }

        if (transaction is not null)
        {
            query = query.Where(row => row.Transaction == transaction);
        }

        if (outcome is not null)
        {
            query = query.Where(row => row.Outcome == outcome);
        }

        if (webOrderNumber is not null)
        {
            query = query.Where(row => row.WebOrderNumber == webOrderNumber);
        }

        List<IntegrationLogEntity> rows = await query.OrderByDescending(row => row.Id).Take(limit ?? DefaultLimit).ToListAsync(cancellationToken);
        return TypedResults.Ok(rows.Select(row => new IntegrationLogEntryResponse(
            row.Id,
            row.At,
            row.Direction,
            row.Program,
            row.Transaction,
            row.Path,
            row.StatusCode,
            row.Outcome,
            row.ErrorCode,
            row.Detail,
            row.DurationMs,
            row.TraceId,
            row.SpanId,
            row.WebOrderNumber)).ToList());
    }

    private static async Task<Results<Ok<List<OutboxEntryResponse>>, ValidationProblem>> ListOutboxAsync(
        string? status,
        int? limit,
        AppDbContext db,
        OutboxOptions options,
        CancellationToken cancellationToken)
    {
        Dictionary<string, string[]> errors = [];
        OutboxStatus? wanted = null;
        if (status is not null)
        {
            if (Enum.TryParse(status, ignoreCase: false, out OutboxStatus parsed) && Enum.IsDefined(parsed))
            {
                wanted = parsed;
            }
            else
            {
                errors["status"] = [$"status must be one of {string.Join(", ", Enum.GetNames<OutboxStatus>())}."];
            }
        }

        ValidateLimit(limit, errors);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        IQueryable<OutboxMessageEntity> query = db.Outbox.AsNoTracking();
        if (wanted is { } filter)
        {
            query = query.Where(row => row.Status == filter);
        }

        List<OutboxMessageEntity> rows = await query.OrderByDescending(row => row.Id).Take(limit ?? DefaultLimit).ToListAsync(cancellationToken);
        return TypedResults.Ok(await ToEntriesAsync(rows, db, options, cancellationToken));
    }

    private static async Task<Results<Ok<OutboxEntryResponse>, ProblemHttpResult>> RetryOutboxAsync(
        int id,
        AppDbContext db,
        OutboxOptions options,
        TimeProvider clock,
        IOutboxControl control,
        CancellationToken cancellationToken)
    {
        OutboxMessageEntity? message = await db.Outbox.SingleOrDefaultAsync(row => row.Id == id, cancellationToken);
        if (message is null)
        {
            return ProblemResults.NotFound($"No outbox row {id}.");
        }

        if (message.Status == OutboxStatus.Done)
        {
            return ProblemResults.Conflict($"Outbox row {id} was already delivered to the ERP.");
        }

        if (message.Status == OutboxStatus.Dispatching && message.LastAttemptAt is { } started && clock.GetUtcNow() - started < options.StaleLock)
        {
            return ProblemResults.Conflict($"Outbox row {id} is being dispatched right now.");
        }

        OutboxStatus seen = message.Status;
        DateTimeOffset? seenAttempt = message.LastAttemptAt;
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        int reset = await db.Outbox
            .Where(row => row.Id == id && row.Status == seen && row.LastAttemptAt == seenAttempt)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.Status, OutboxStatus.Pending)
                    .SetProperty(row => row.Attempts, 0)
                    .SetProperty(row => row.NextAttemptAt, (DateTimeOffset?)null),
                cancellationToken);
        if (reset == 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return ProblemResults.Conflict($"Outbox row {id} is being dispatched right now.");
        }

        await db.Entry(message).ReloadAsync(cancellationToken);
        OrderEntity order = await db.Orders.Include(o => o.Events).SingleAsync(o => o.Id == message.OrderId, cancellationToken);
        order.Status = OrderStatus.Queued;
        order.Events.Add(new OrderEventEntity
        {
            At = clock.GetUtcNow(),
            Step = "RetryRequested",
            Message = "An operator asked for another delivery attempt",
            TraceId = System.Diagnostics.Activity.Current?.TraceId.ToString(),
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        control.Wake();
        return TypedResults.Ok((await ToEntriesAsync([message], db, options, cancellationToken)).Single());
    }

    private static async Task<Results<Ok<ChaosSettings>, ProblemHttpResult>> GetChaosAsync(IErpClient erp, CancellationToken cancellationToken)
    {
        try
        {
            return TypedResults.Ok(await erp.GetChaosAsync(cancellationToken));
        }
        catch (ErpUnavailableException exception)
        {
            return ProblemResults.ErpUnavailable(exception.Message);
        }
    }

    private static async Task<Results<Ok<ChaosSettings>, ValidationProblem, ProblemHttpResult>> SetChaosAsync(
        ChaosSettings? change,
        IErpClient erp,
        CancellationToken cancellationToken)
    {
        if (change is null)
        {
            return ProblemResults.Invalid("body", "A JSON body is required.");
        }

        Dictionary<string, string[]> errors = [];
        if (change.LatencyMs is < 0 or > 60_000)
        {
            errors["latencyMs"] = ["latencyMs must be from 0 to 60000."];
        }

        if (change.ErrorRate is { } rate && !(rate >= 0d && rate <= 1d))
        {
            errors["errorRate"] = ["errorRate must be from 0 to 1."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        try
        {
            return TypedResults.Ok(await erp.SetChaosAsync(change, cancellationToken));
        }
        catch (ErpUnavailableException exception)
        {
            return ProblemResults.ErpUnavailable(exception.Message);
        }
    }

    private static Results<Ok<DemoModeResponse>, ValidationProblem> SetDemoMode(DemoModeRequest? request, DemoMode demo)
    {
        if (request?.NaiveRetry is not { } naiveRetry)
        {
            return ProblemResults.Invalid("naiveRetry", "naiveRetry is required.");
        }

        demo.NaiveRetry = naiveRetry;
        return TypedResults.Ok(new DemoModeResponse(demo.NaiveRetry));
    }

    private static async Task<Results<Ok<ErpOrdersSnapshot>, ProblemHttpResult>> GetErpOrdersAsync(IErpClient erp, CancellationToken cancellationToken)
    {
        try
        {
            return TypedResults.Ok(await erp.GetOrdersSnapshotAsync(cancellationToken));
        }
        catch (ErpUnavailableException exception)
        {
            return ProblemResults.ErpUnavailable(exception.Message);
        }
    }

    private static async Task<Results<Ok<ShipOrderOutcomeResponse>, ValidationProblem, ProblemHttpResult>> ShipErpOrderAsync(
        string orderNo,
        ShipOrderRequest? request,
        IErpClient erp,
        AppDbContext db,
        EdiDocumentReader documents,
        CancellationToken cancellationToken)
    {
        Dictionary<string, string[]> errors = [];
        if (!ErpOrderNumber().IsMatch(orderNo))
        {
            errors["orderNo"] = ["orderNo must be CO followed by six digits."];
        }

        if (request?.Carrier is { Length: < 2 or > 4 })
        {
            errors["carrier"] = ["carrier has 2 to 4 characters."];
        }

        if (request?.BillOfLading is { Length: 0 or > 30 })
        {
            errors["billOfLading"] = ["billOfLading has 1 to 30 characters."];
        }

        if (request?.PackCount is < 1 or > 999)
        {
            errors["packCount"] = ["packCount is from 1 to 999."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        ErpShipOutcome shipped;
        try
        {
            shipped = await erp.ShipOrderAsync(orderNo, new ErpShipRequest(request?.Carrier, null, request?.BillOfLading, request?.PackCount, null), cancellationToken);
        }
        catch (ErpBusinessException exception) when (exception.Code == "NOT_FOUND")
        {
            return ProblemResults.NotFound(exception.Message);
        }
        catch (ErpBusinessException exception)
        {
            return ProblemResults.Conflict(exception.Message);
        }
        catch (ErpUnavailableException exception)
        {
            return ProblemResults.ErpUnavailable(exception.Message);
        }

        OrderEntity order = await db.Orders.AsNoTracking().SingleAsync(candidate => candidate.ErpOrderNumber == orderNo, cancellationToken);
        List<EdiDocumentSummaryResponse> produced = await documents.ListAsync(
            new EdiDocumentFilter(null, EdiDocumentEntity.Outbound, null, null, order.WebOrderNumber, MaxLimit),
            cancellationToken);
        produced = [.. produced.Where(document => document.Type is EdiDocumentTypes.ShipNotice or EdiDocumentTypes.Invoice).OrderBy(document => document.Id)];
        ErpShipment shipment = shipped.Shipment;
        return TypedResults.Ok(new ShipOrderOutcomeResponse(
            orderNo,
            order.WebOrderNumber,
            shipment.ShippedAt,
            shipment.Carrier,
            shipment.BillOfLading,
            shipment.PackCount,
            shipment.InvoiceNumber,
            shipment.InvoiceAmount,
            order.Status.ToString(),
            produced));
    }

    private static void ValidateLimit(int? limit, Dictionary<string, string[]> errors)
    {
        if (limit is < 1 or > MaxLimit)
        {
            errors["limit"] = [$"limit must be from 1 to {MaxLimit}."];
        }
    }

    private static async Task<List<OutboxEntryResponse>> ToEntriesAsync(IReadOnlyList<OutboxMessageEntity> rows, AppDbContext db, OutboxOptions options, CancellationToken cancellationToken)
    {
        int[] orderIds = [.. rows.Select(row => row.OrderId).Distinct()];
        Dictionary<int, OrderEntity> orders = await db.Orders.AsNoTracking().Where(order => orderIds.Contains(order.Id)).ToDictionaryAsync(order => order.Id, cancellationToken);
        return [.. rows.Select(row =>
        {
            OrderEntity order = orders[row.OrderId];
            return new OutboxEntryResponse(
                row.Id,
                order.WebOrderNumber,
                order.CustomerId,
                order.Status.ToString(),
                row.Status.ToString(),
                row.Step.ToString(),
                row.Attempts,
                options.MaxAttempts,
                row.CreatedAt,
                row.LastAttemptAt,
                row.NextAttemptAt,
                row.LastError,
                row.ErpBatchNumber ?? order.ErpBatchNumber,
                order.ErpOrderNumber,
                row.TraceId);
        })];
    }

    [System.Text.RegularExpressions.GeneratedRegex("^CO[0-9]{6}$")]
    private static partial System.Text.RegularExpressions.Regex ErpOrderNumber();
}
