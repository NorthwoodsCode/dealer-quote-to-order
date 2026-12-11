using DealerQuoteToOrder.Domain.Orders;

namespace DealerQuoteToOrder.Api.Data.Entities;

/// <summary>An order accepted by the storefront.</summary>
public sealed class OrderEntity
{
    /// <summary>Database identity; the web order number is derived from it.</summary>
    public int Id { get; init; }

    /// <summary>Customer-facing number such as <c>W-000001</c>; unique, assigned in the insert transaction.</summary>
    public string WebOrderNumber { get; set; } = string.Empty;

    /// <summary>Owning customer id.</summary>
    public required string CustomerId { get; init; }

    /// <summary>Ship-to id.</summary>
    public required string ShipToId { get; init; }

    /// <summary>Customer purchase order number.</summary>
    public required string PoNumber { get; init; }

    /// <summary>Optional job name.</summary>
    public string? JobName { get; init; }

    /// <summary>Optional free-text notes.</summary>
    public string? Notes { get; init; }

    /// <summary>Where the order came from.</summary>
    public required OrderSource Source { get; init; }

    /// <summary>Lifecycle status.</summary>
    public required OrderStatus Status { get; set; }

    /// <summary>ISO currency code.</summary>
    public required string Currency { get; init; }

    /// <summary>Client key that makes a repeated submit return this order.</summary>
    public required string IdempotencyKey { get; init; }

    /// <summary>Email of the submitting user.</summary>
    public required string UserEmail { get; init; }

    /// <summary>When the order was accepted.</summary>
    public required DateTimeOffset SubmittedAt { get; init; }

    /// <summary>ERP batch number once the batch head exists.</summary>
    public string? ErpBatchNumber { get; set; }

    /// <summary>ERP customer order number once confirmed.</summary>
    public string? ErpOrderNumber { get; set; }

    /// <summary>True when a line kept a cached price because the ERP was unavailable at submit.</summary>
    public bool PriceConfirmedAtDispatch { get; init; }

    /// <summary>The EDI trading partner, for an order that came in as an 850.</summary>
    public string? PartnerId { get; set; }

    /// <summary>When the ERP reported the shipment.</summary>
    public DateTimeOffset? ShippedAt { get; set; }

    /// <summary>Carrier code.</summary>
    public string? Carrier { get; set; }

    /// <summary>Carrier name.</summary>
    public string? CarrierName { get; set; }

    /// <summary>Bill of lading number.</summary>
    public string? BillOfLading { get; set; }

    /// <summary>Number of packs.</summary>
    public int? PackCount { get; set; }

    /// <summary>JSON array of the SSCC-18 numbers assigned to the packs, for an EDI order.</summary>
    public string? SsccsJson { get; set; }

    /// <summary>Invoice number.</summary>
    public string? InvoiceNumber { get; set; }

    /// <summary>Invoice amount.</summary>
    public decimal? InvoiceAmount { get; set; }

    /// <summary>When the ERP reported the invoice.</summary>
    public DateTimeOffset? InvoicedAt { get; set; }

    /// <summary>The order lines.</summary>
    public List<OrderLineEntity> Lines { get; init; } = [];

    /// <summary>The timeline events.</summary>
    public List<OrderEventEntity> Events { get; init; } = [];
}
