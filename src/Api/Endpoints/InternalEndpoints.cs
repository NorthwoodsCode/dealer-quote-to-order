using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Edi;
using DealerQuoteToOrder.Api.Erp;
using DealerQuoteToOrder.Api.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DealerQuoteToOrder.Api.Endpoints;

/// <summary>
/// <c>/api/v1/internal</c>: the route the ERP mock posts ship and invoice events to. It is not a browser route; it takes the shared secret
/// in <c>X-Erp-Events-Secret</c> and nothing else, and with no secret configured it answers 401 to everyone.
/// </summary>
public static partial class InternalEndpoints
{
    private const int MaxPacks = 999;

    /// <summary>Maps the events route.</summary>
    public static IEndpointRouteBuilder MapInternal(this IEndpointRouteBuilder routes)
    {
        routes.MapPost("/api/v1/internal/erp-events", ReceiveAsync).WithName("receiveErpEvent");
        return routes;
    }

    private static async Task<Results<Ok<ErpEventOutcomeResponse>, ValidationProblem, ProblemHttpResult>> ReceiveAsync(
        HttpRequest http,
        ErpEventRequest? request,
        ErpEventsOptions options,
        ErpEventHandler handler,
        CancellationToken cancellationToken)
    {
        if (!SecretMatches(options.Secret, http.Headers[ErpEventsOptions.SecretHeader].ToString()))
        {
            return TypedResults.Problem(title: "Unauthorized", detail: $"A valid {ErpEventsOptions.SecretHeader} header is required.", statusCode: StatusCodes.Status401Unauthorized);
        }

        Dictionary<string, string[]> errors = Validate(request);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        ErpEventResult result = await handler.ApplyAsync(request!.Type!, request.OrderNo!, request.At!.Value, request.Shipment, request.Invoice, cancellationToken);
        return result.Failure switch
        {
            ErpEventFailure.NotFound => ProblemResults.NotFound($"No order carries the ERP order number {request.OrderNo}."),
            ErpEventFailure.NotShipped => ProblemResults.Conflict($"Order {request.OrderNo} has not shipped, so it cannot be invoiced."),
            ErpEventFailure.CurrencyMismatch => TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["invoice.currency"] = ["currency must be the order's currency."] }),
            _ => TypedResults.Ok(result.Outcome!),
        };
    }

    private static bool SecretMatches(string? configured, string presented) =>
        configured is not null
        && CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(configured)), SHA256.HashData(Encoding.UTF8.GetBytes(presented)));

    private static Dictionary<string, string[]> Validate(ErpEventRequest? request)
    {
        Dictionary<string, string[]> errors = [];
        if (request is null)
        {
            errors["body"] = ["A JSON body is required."];
            return errors;
        }

        if (request.Type is not ("shipped" or "invoiced"))
        {
            errors["type"] = ["type must be shipped or invoiced."];
        }

        if (request.OrderNo is null || !OrderNumber().IsMatch(request.OrderNo))
        {
            errors["orderNo"] = ["orderNo must be CO followed by six digits."];
        }

        if (request.At is null)
        {
            errors["at"] = ["at is required."];
        }

        if (request.Type == "shipped")
        {
            ValidateShipment(request.Shipment, errors);
        }
        else if (request.Type == "invoiced")
        {
            ValidateInvoice(request.Invoice, errors);
        }

        return errors;
    }

    private static void ValidateShipment(ErpShipmentEvent? shipment, Dictionary<string, string[]> errors)
    {
        if (shipment is null)
        {
            errors["shipment"] = ["shipment is required with type shipped."];
            return;
        }

        if (shipment.Carrier is not { Length: >= 2 and <= 4 })
        {
            errors["shipment.carrier"] = ["carrier is required and has 2 to 4 characters."];
        }

        if (shipment.CarrierName is not { Length: >= 1 and <= 60 })
        {
            errors["shipment.carrierName"] = ["carrierName is required and has 1 to 60 characters."];
        }

        if (shipment.BillOfLading is not { Length: >= 1 and <= 30 })
        {
            errors["shipment.billOfLading"] = ["billOfLading is required and has 1 to 30 characters."];
        }

        if (shipment.PackCount is not (>= 1 and <= MaxPacks))
        {
            errors["shipment.packCount"] = [$"packCount is required and is from 1 to {MaxPacks}."];
        }

        if (shipment.PackWeightsLbs is not { Count: >= 1 and <= MaxPacks } weights || weights.Any(weight => weight <= 0))
        {
            errors["shipment.packWeightsLbs"] = [$"packWeightsLbs is required: 1 to {MaxPacks} weights above zero."];
        }
        else if (shipment.PackCount is { } count && count != weights.Count)
        {
            errors["shipment.packWeightsLbs"] = ["packWeightsLbs must hold one weight per pack."];
        }
    }

    private static void ValidateInvoice(ErpInvoiceEvent? invoice, Dictionary<string, string[]> errors)
    {
        if (invoice is null)
        {
            errors["invoice"] = ["invoice is required with type invoiced."];
            return;
        }

        if (invoice.InvoiceNumber is not { Length: >= 1 and <= 20 })
        {
            errors["invoice.invoiceNumber"] = ["invoiceNumber is required and has 1 to 20 characters."];
        }

        if (invoice.Amount is null or < 0)
        {
            errors["invoice.amount"] = ["amount is required and is not negative."];
        }

        if (invoice.Currency is not { Length: 3 })
        {
            errors["invoice.currency"] = ["currency is required and has 3 characters."];
        }
    }

    [GeneratedRegex("^CO[0-9]{6}$")]
    private static partial Regex OrderNumber();
}
