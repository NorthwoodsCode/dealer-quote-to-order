using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Domain.Carts;
using DealerQuoteToOrder.Domain.Orders;

namespace DealerQuoteToOrder.Api.Endpoints;

/// <summary>Shapes order rows for the wire; shared by the order routes and the agent tools.</summary>
public static class OrderPresenter
{
    /// <summary>The list shape of an order; its lines must be loaded.</summary>
    public static OrderSummaryResponse Summary(OrderEntity order)
    {
        ArgumentNullException.ThrowIfNull(order);
        return new OrderSummaryResponse(
            order.WebOrderNumber,
            order.Status.ToString(),
            order.PoNumber,
            order.JobName,
            SourceWire(order.Source),
            order.ErpOrderNumber,
            order.Lines.Sum(line => line.ExtendedPrice),
            order.Currency,
            order.SubmittedAt);
    }

    /// <summary>The detail shape of an order; its lines and events must be loaded.</summary>
    public static OrderResponse Detail(OrderEntity order, string customerName, string shipToName)
    {
        ArgumentNullException.ThrowIfNull(order);
        return new OrderResponse(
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
            [.. order.Events.OrderBy(orderEvent => orderEvent.Id).Select(orderEvent => new TimelineEventResponse(orderEvent.At, orderEvent.Step, orderEvent.Message, orderEvent.TraceId))]);
    }

    /// <summary>The order source in lower case, as the contract spells it.</summary>
    public static string SourceWire(OrderSource source) => source.ToString().ToLowerInvariant();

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
}
