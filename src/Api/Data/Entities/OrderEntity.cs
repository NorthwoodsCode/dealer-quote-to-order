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

    /// <summary>The order lines.</summary>
    public List<OrderLineEntity> Lines { get; init; } = [];

    /// <summary>The timeline events.</summary>
    public List<OrderEventEntity> Events { get; init; } = [];
}
