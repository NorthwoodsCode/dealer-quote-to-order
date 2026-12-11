using System.Security.Claims;
using DealerQuoteToOrder.Api.Carts;
using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Api.Erp;
using DealerQuoteToOrder.Api.Http;
using DealerQuoteToOrder.Api.Security;
using DealerQuoteToOrder.Domain.Carts;
using DealerQuoteToOrder.Domain.Handlers;
using DealerQuoteToOrder.Domain.Orders;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Endpoints;

/// <summary>Order routes under <c>/api/v1/orders</c>; every route needs a signed-in user.</summary>
public static class OrderEndpoints
{
    private const int MinKeyLength = 8;
    private const int MaxKeyLength = 128;
    private const int MaxPoLength = 20;
    private const int MaxJobNameLength = 30;
    private const int MaxNotesLength = 500;

    private static readonly HashSet<string> ChainFields = new(["poNumber", "jobName", "notes", "cart", "shipTo"], StringComparer.Ordinal);

    /// <summary>Maps the submit, list and detail routes.</summary>
    public static IEndpointRouteBuilder MapOrders(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapGroup("/api/v1/orders").RequireAuthorization();
        group.MapPost("/", SubmitAsync).WithName("submitOrder");
        group.MapGet("/", ListAsync).WithName("listOrders");
        group.MapGet("/{webOrderNumber}", GetAsync).WithName("getOrder");
        return routes;
    }

    private static async Task<Results<Accepted<OrderSubmittedResponse>, ValidationProblem, ProblemHttpResult>> SubmitAsync(
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        SubmitOrderRequest request,
        ClaimsPrincipal principal,
        AppDbContext db,
        CartRepository carts,
        [FromServices] IEnumerable<IHandler<SubmitOrderParameter, SubmitOrderResult>> handlers,
        CancellationToken cancellationToken)
    {
        if (!CustomerScope.TryGet(principal, out string customerId))
        {
            return ProblemResults.Forbidden("Orders belong to a dealer customer; this user has none.");
        }

        string key = idempotencyKey?.Trim() ?? string.Empty;
        if (key.Length is < MinKeyLength or > MaxKeyLength)
        {
            return ProblemResults.Invalid("Idempotency-Key", $"The Idempotency-Key header is required and must have from {MinKeyLength} to {MaxKeyLength} characters.");
        }

        OrderEntity? existing = await FindByKeyAsync(db, customerId, key, cancellationToken);
        if (existing is not null)
        {
            return Accepted(existing);
        }

        CartEntity cartEntity = await carts.GetOrCreateAsync(customerId, cancellationToken);
        Dictionary<string, string[]> errors = await ValidateRequestAsync(request, cartEntity, customerId, db, cancellationToken);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        string shipToId = string.IsNullOrWhiteSpace(request.ShipToId) ? cartEntity.ShipToId : request.ShipToId.Trim();
        SubmitOrderParameter parameter = new(
            CartRepository.ToDomain(cartEntity),
            OrderSource.Web,
            key,
            request.PoNumber!.Trim(),
            request.JobName,
            request.Notes,
            customerId,
            shipToId,
            DemoClaims.Email(principal) ?? string.Empty);

        SubmitOrderResult result;
        try
        {
            result = await HandlerChainBuilder.Build(handlers).ExecuteAsync(parameter, new SubmitOrderResult(), cancellationToken);
        }
        catch (ErpUnavailableException exception)
        {
            return ProblemResults.ErpUnavailable(exception.Message);
        }
        catch (DbUpdateException)
        {
            if (db.Database.CurrentTransaction is { } open)
            {
                await open.RollbackAsync(CancellationToken.None);
                await open.DisposeAsync();
            }

            db.ChangeTracker.Clear();
            OrderEntity? raced = await FindByKeyAsync(db, customerId, key, cancellationToken);
            return raced is null ? throw new InvalidOperationException("The order could not be stored.") : Accepted(raced);
        }

        if (result.Failed)
        {
            return TypedResults.ValidationProblem(GroupErrors(result.Errors));
        }

        Order order = result.Order ?? throw new InvalidOperationException("The chain finished without an order.");
        return TypedResults.Accepted(
            $"/api/v1/orders/{order.WebOrderNumber}",
            new OrderSubmittedResponse(order.WebOrderNumber, OrderStatus.Queued.ToString(), null, result.PriceConfirmedAtDispatch));
    }

    private static async Task<Results<Ok<List<OrderSummaryResponse>>, ProblemHttpResult>> ListAsync(
        ClaimsPrincipal principal,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        IQueryable<OrderEntity> query = db.Orders.AsNoTracking().Include(order => order.Lines);
        if (!CustomerScope.IsOps(principal))
        {
            if (!CustomerScope.TryGet(principal, out string customerId))
            {
                return ProblemResults.Forbidden("This user has no customer.");
            }

            query = query.Where(order => order.CustomerId == customerId);
        }

        List<OrderEntity> orders = await query.OrderByDescending(order => order.Id).ToListAsync(cancellationToken);
        return TypedResults.Ok(orders.Select(order => new OrderSummaryResponse(
            order.WebOrderNumber,
            order.Status.ToString(),
            order.PoNumber,
            order.JobName,
            SourceWire(order.Source),
            order.ErpOrderNumber,
            order.Lines.Sum(line => line.ExtendedPrice),
            order.Currency,
            order.SubmittedAt)).ToList());
    }

    private static async Task<Results<Ok<OrderResponse>, ProblemHttpResult>> GetAsync(
        string webOrderNumber,
        ClaimsPrincipal principal,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        if (!WebOrderNumbers.IsValid(webOrderNumber))
        {
            return ProblemResults.NotFound($"No order '{webOrderNumber}'.");
        }

        OrderEntity? order = await db.Orders.AsNoTracking()
            .Include(o => o.Lines)
            .Include(o => o.Events)
            .SingleOrDefaultAsync(o => o.WebOrderNumber == webOrderNumber, cancellationToken);
        if (order is null)
        {
            return ProblemResults.NotFound($"No order '{webOrderNumber}'.");
        }

        bool isOps = CustomerScope.IsOps(principal);
        if (!isOps && (!CustomerScope.TryGet(principal, out string customerId) || customerId != order.CustomerId))
        {
            return ProblemResults.Forbidden("This order belongs to another customer.");
        }

        string customerName = await db.Customers.AsNoTracking().Where(c => c.Id == order.CustomerId).Select(c => c.Name).SingleAsync(cancellationToken);
        string shipToName = await db.ShipTos.AsNoTracking().Where(s => s.Id == order.ShipToId).Select(s => s.Name).SingleAsync(cancellationToken);
        return TypedResults.Ok(new OrderResponse(
            order.WebOrderNumber,
            order.Status.ToString(),
            SourceWire(order.Source),
            order.PoNumber,
            order.JobName,
            order.Notes,
            new NamedReference(order.CustomerId, customerName),
            new NamedReference(order.ShipToId, shipToName),
            [.. order.Lines.OrderBy(line => line.LineNumber).Select(line => new OrderLineResponse(
                line.LineNumber,
                line.ProductId,
                line.ProductName,
                line.Uom,
                line.Qty,
                line.UnitPrice,
                line.ExtendedPrice,
                line.ErpLineNumber,
                LineConfigurationResponse.From(line.ConfigurationJson is null ? null : JsonColumns.Read<LineConfiguration>(line.ConfigurationJson))))],
            order.Lines.Sum(line => line.ExtendedPrice),
            order.Currency,
            order.ErpOrderNumber,
            order.ErpBatchNumber,
            order.PriceConfirmedAtDispatch,
            order.PartnerId,
            ShipmentOf(order),
            InvoiceOf(order),
            order.SubmittedAt,
            [.. order.Events.OrderBy(orderEvent => orderEvent.Id).Select(orderEvent => new TimelineEventResponse(orderEvent.At, orderEvent.Step, orderEvent.Message, orderEvent.TraceId))]));
    }

    private static OrderShipmentResponse? ShipmentOf(OrderEntity order) =>
        order.ShippedAt is { } shippedAt
            ? new OrderShipmentResponse(
                shippedAt,
                order.Carrier ?? string.Empty,
                order.CarrierName,
                order.BillOfLading ?? string.Empty,
                order.PackCount ?? 0,
                order.SsccsJson is null ? null : JsonColumns.Read<List<string>>(order.SsccsJson))
            : null;

    private static OrderInvoiceResponse? InvoiceOf(OrderEntity order) =>
        order.InvoicedAt is { } invoicedAt
            ? new OrderInvoiceResponse(invoicedAt, order.InvoiceNumber ?? string.Empty, order.InvoiceAmount ?? 0m, order.Currency)
            : null;

    private static string SourceWire(OrderSource source) => source.ToString().ToLowerInvariant();

    private static Task<OrderEntity?> FindByKeyAsync(AppDbContext db, string customerId, string key, CancellationToken cancellationToken) =>
        db.Orders.AsNoTracking().SingleOrDefaultAsync(order => order.CustomerId == customerId && order.IdempotencyKey == key, cancellationToken);

    private static Accepted<OrderSubmittedResponse> Accepted(OrderEntity order) =>
        TypedResults.Accepted(
            $"/api/v1/orders/{order.WebOrderNumber}",
            new OrderSubmittedResponse(order.WebOrderNumber, order.Status.ToString(), order.ErpOrderNumber, order.PriceConfirmedAtDispatch));

    private static async Task<Dictionary<string, string[]>> ValidateRequestAsync(
        SubmitOrderRequest request,
        CartEntity cart,
        string customerId,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        Dictionary<string, string[]> errors = [];
        string po = request.PoNumber?.Trim() ?? string.Empty;
        if (po.Length == 0)
        {
            errors["poNumber"] = ["poNumber is required."];
        }
        else if (po.Length > MaxPoLength)
        {
            errors["poNumber"] = [$"poNumber has at most {MaxPoLength} characters."];
        }

        if (request.JobName is { Length: > MaxJobNameLength })
        {
            errors["jobName"] = [$"jobName has at most {MaxJobNameLength} characters."];
        }

        if (request.Notes is { Length: > MaxNotesLength })
        {
            errors["notes"] = [$"notes has at most {MaxNotesLength} characters."];
        }

        if (!string.IsNullOrWhiteSpace(request.ShipToId))
        {
            string shipToId = request.ShipToId.Trim();
            if (!await db.ShipTos.AsNoTracking().AnyAsync(shipTo => shipTo.Id == shipToId && shipTo.CustomerId == customerId, cancellationToken))
            {
                errors["shipToId"] = [$"'{shipToId}' is not a ship-to of this customer."];
            }
        }

        if (cart.Lines.Count == 0)
        {
            errors["cart"] = ["The cart is empty."];
        }

        return errors;
    }

    private static Dictionary<string, string[]> GroupErrors(IEnumerable<string> errors) =>
        errors
            .Select(error =>
            {
                int split = error.IndexOf(": ", StringComparison.Ordinal);
                return split > 0 && ChainFields.Contains(error[..split])
                    ? (Field: error[..split], Message: error[(split + 2)..])
                    : (Field: "order", Message: error);
            })
            .GroupBy(error => error.Field, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Select(error => error.Message).ToArray(), StringComparer.Ordinal);
}
