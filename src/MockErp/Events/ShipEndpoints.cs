using DealerQuoteToOrder.MockErp.Auth;
using DealerQuoteToOrder.MockErp.Orders;

namespace DealerQuoteToOrder.MockErp.Events;

/// <summary>Body of <c>POST /_events/ship/{orderNo}</c>; every value is optional.</summary>
/// <param name="Carrier">Carrier code, 2 to 4 characters.</param>
/// <param name="CarrierName">Carrier name, up to 60 characters.</param>
/// <param name="BillOfLading">Bill of lading, up to 30 characters.</param>
/// <param name="PackCount">Number of packs, 1 to 999.</param>
/// <param name="PackWeightsLbs">One weight per pack, in pounds.</param>
public sealed record ShipBody(
    string? Carrier,
    string? CarrierName,
    string? BillOfLading,
    int? PackCount,
    IReadOnlyList<decimal>? PackWeightsLbs);

/// <summary>The shipment, and the event types the Api accepted.</summary>
/// <param name="Orno">The customer order number.</param>
/// <param name="Shipment">What was recorded.</param>
/// <param name="Posted">Event types the Api accepted, in order.</param>
public sealed record ShipOutcome(string Orno, Shipment Shipment, IReadOnlyList<string> Posted);

/// <summary><c>POST /_events/ship/{orderNo}</c>: ships and invoices a confirmed order, then tells the Api.</summary>
public static partial class ShipEndpoints
{
    private const int MaxPacks = 999;

    /// <summary>Maps the route behind the bearer filter.</summary>
    public static IEndpointRouteBuilder MapShipEvents(this IEndpointRouteBuilder routes)
    {
        routes.MapPost("/_events/ship/{orderNo}", ShipAsync)
            .RequireBearer()
            .WithName("shipOrder");
        return routes;
    }

    private static async Task<IResult> ShipAsync(string orderNo, ShipBody? body, ErpStore store, ErpEventsPoster poster, CancellationToken cancellationToken)
    {
        if (!OrderNumber().IsMatch(orderNo))
        {
            return Problem(StatusCodes.Status400BadRequest, "Invalid order number", "The order number is CO followed by six digits.");
        }

        ShipBody request = body ?? new ShipBody(null, null, null, null, null);
        if (Validate(request) is { } invalid)
        {
            return Problem(StatusCodes.Status400BadRequest, "Invalid ship request", invalid);
        }

        StoreFailure failure = store.Ship(orderNo, new ShipRequest(request.Carrier, request.CarrierName, request.BillOfLading, request.PackCount, request.PackWeightsLbs), out ConfirmedOrder? shipped, out bool invoiceOnly);
        if (failure == StoreFailure.NotFound)
        {
            return Problem(StatusCodes.Status404NotFound, "Order not found", $"No confirmed order {orderNo}.");
        }

        if (failure == StoreFailure.AlreadyShipped || shipped?.Shipment is null)
        {
            return Problem(StatusCodes.Status409Conflict, "Already shipped", $"Order {orderNo} has already shipped and both events were delivered.");
        }

        EventPostOutcome outcome = await poster.PostAsync(shipped, invoiceOnly, cancellationToken);
        if (outcome.Failure is not null)
        {
            if (invoiceOnly || outcome.Posted.Contains("shipped"))
            {
                store.MarkInvoicePending(orderNo);
                return Problem(StatusCodes.Status502BadGateway, "Invoice event not accepted", $"{outcome.Failure} The shipment stands; ship again to resend the invoice event.");
            }

            store.Unship(orderNo);
            return Problem(StatusCodes.Status502BadGateway, "Events not accepted", $"{outcome.Failure} The shipment was rolled back.");
        }

        store.ClearInvoicePending(orderNo);
        return TypedResults.Ok(new ShipOutcome(orderNo, shipped.Shipment, outcome.Posted));
    }

    private static string? Validate(ShipBody body)
    {
        if (body.Carrier is { Length: < 2 or > 4 })
        {
            return "carrier must be 2 to 4 characters.";
        }

        if (body.CarrierName is { Length: > 60 })
        {
            return "carrierName must be at most 60 characters.";
        }

        if (body.BillOfLading is { Length: > 30 or 0 })
        {
            return "billOfLading must be 1 to 30 characters.";
        }

        if (body.PackCount is < 1 or > MaxPacks)
        {
            return $"packCount must be 1 to {MaxPacks}.";
        }

        if (body.PackWeightsLbs is { } weights)
        {
            if (weights.Count is 0 or > MaxPacks || weights.Any(weight => weight <= 0))
            {
                return $"packWeightsLbs must hold 1 to {MaxPacks} positive weights.";
            }

            if (body.PackCount is { } count && count != weights.Count)
            {
                return "packCount must equal the number of packWeightsLbs.";
            }
        }

        return null;
    }

    private static IResult Problem(int status, string title, string detail) =>
        Results.Problem(statusCode: status, title: title, detail: detail);

    [System.Text.RegularExpressions.GeneratedRegex("^CO[0-9]{6}$")]
    private static partial System.Text.RegularExpressions.Regex OrderNumber();
}
