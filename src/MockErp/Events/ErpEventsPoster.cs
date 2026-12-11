using DealerQuoteToOrder.MockErp.Orders;

namespace DealerQuoteToOrder.MockErp.Events;

/// <summary>What posting the two events achieved.</summary>
/// <param name="Posted">Event types the Api accepted, in order.</param>
/// <param name="Failure">Why posting stopped, or null when both were accepted.</param>
public sealed record EventPostOutcome(IReadOnlyList<string> Posted, string? Failure);

/// <summary>Posts the <c>shipped</c> and then the <c>invoiced</c> event of a shipped order to the Api.</summary>
public sealed class ErpEventsPoster(IHttpClientFactory clients, ErpEventsTarget target)
{
    /// <summary>Name of the HttpClient the events go through.</summary>
    public const string ClientName = "api-events";

    /// <summary>Posts the shipped and the invoiced event, or only the invoiced one, stopping at the first the Api does not accept with a 2xx.</summary>
    public async Task<EventPostOutcome> PostAsync(ConfirmedOrder order, bool invoiceOnly, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(order);
        Shipment shipment = order.Shipment ?? throw new ArgumentException("The order has not shipped.", nameof(order));
        if (!target.IsConfigured)
        {
            return new EventPostOutcome([], $"The Api events target is not configured; set {ErpEventsTarget.ApiUrlVariable} and {ErpEventsTarget.SecretVariable}.");
        }

        List<string> posted = [];
        object shipped = new
        {
            type = "shipped",
            orderNo = order.Orno,
            at = shipment.ShippedAt,
            shipment = new
            {
                carrier = shipment.Carrier,
                carrierName = shipment.CarrierName,
                billOfLading = shipment.BillOfLading,
                packCount = shipment.PackCount,
                packWeightsLbs = shipment.PackWeightsLbs,
            },
        };
        object invoiced = new
        {
            type = "invoiced",
            orderNo = order.Orno,
            at = shipment.ShippedAt,
            invoice = new
            {
                invoiceNumber = shipment.InvoiceNumber,
                amount = shipment.InvoiceAmount,
                currency = shipment.Currency,
            },
        };

        (string Type, object Body)[] events = invoiceOnly ? [("invoiced", invoiced)] : [("shipped", shipped), ("invoiced", invoiced)];
        foreach ((string type, object body) in events)
        {
            string? failure = await PostOneAsync(type, body, cancellationToken);
            if (failure is not null)
            {
                return new EventPostOutcome(posted, failure);
            }

            posted.Add(type);
        }

        return new EventPostOutcome(posted, null);
    }

    private async Task<string?> PostOneAsync(string type, object body, CancellationToken cancellationToken)
    {
        try
        {
            using HttpClient client = clients.CreateClient(ClientName);
            using HttpResponseMessage response = await client.PostAsJsonAsync(new Uri(ErpEventsTarget.EventsPath, UriKind.Relative), body, cancellationToken);
            return response.IsSuccessStatusCode
                ? null
                : $"The Api answered HTTP {(int)response.StatusCode} to the {type} event.";
        }
        catch (HttpRequestException exception)
        {
            return $"The Api did not answer the {type} event: {exception.Message}";
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return $"The Api timed out answering the {type} event.";
        }
    }
}
