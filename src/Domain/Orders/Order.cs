using DealerQuoteToOrder.Domain.Carts;

namespace DealerQuoteToOrder.Domain.Orders;

/// <summary>Where an order came from.</summary>
public enum OrderSource
{
    /// <summary>The storefront.</summary>
    Web,

    /// <summary>An EDI trading partner.</summary>
    Edi,

    /// <summary>An AI agent through the tool layer.</summary>
    Agent,
}

/// <summary>Where an order is in its life.</summary>
public enum OrderStatus
{
    /// <summary>Accepted and waiting for the ERP.</summary>
    Queued,

    /// <summary>Entered in the ERP.</summary>
    Submitted,

    /// <summary>Shipped.</summary>
    Shipped,

    /// <summary>Invoiced.</summary>
    Invoiced,

    /// <summary>Given up after repeated failures.</summary>
    DeadLettered,
}

/// <summary>One line of an order.</summary>
/// <param name="LineNumber">One-based line number.</param>
/// <param name="ProductId">Product item number.</param>
/// <param name="ProductName">Product name at order time.</param>
/// <param name="Uom">Unit of measure code.</param>
/// <param name="Qty">Quantity in that unit.</param>
/// <param name="UnitPrice">Price per unit.</param>
/// <param name="ExtendedPrice">Unit price times quantity.</param>
/// <param name="Configuration">The configuration, for a configured line.</param>
public sealed record OrderLine(
    int LineNumber,
    string ProductId,
    string ProductName,
    string Uom,
    int Qty,
    decimal UnitPrice,
    decimal ExtendedPrice,
    LineConfiguration? Configuration);

/// <summary>An order placed by a customer.</summary>
/// <param name="WebOrderNumber">Order number from <see cref="WebOrderNumbers"/>.</param>
/// <param name="CustomerId">Customer code.</param>
/// <param name="ShipToId">Ship-to code.</param>
/// <param name="PoNumber">The customer's purchase order number.</param>
/// <param name="JobName">Optional job name.</param>
/// <param name="Notes">Optional notes.</param>
/// <param name="Source">Channel the order came through.</param>
/// <param name="Status">Current status.</param>
/// <param name="Lines">Order lines.</param>
/// <param name="Currency">ISO currency code.</param>
/// <param name="IdempotencyKey">Key that makes a resubmission return the same order.</param>
/// <param name="SubmittedAt">When the order was submitted.</param>
public sealed record Order(
    string WebOrderNumber,
    string CustomerId,
    string ShipToId,
    string PoNumber,
    string? JobName,
    string? Notes,
    OrderSource Source,
    OrderStatus Status,
    IReadOnlyList<OrderLine> Lines,
    string Currency,
    string IdempotencyKey,
    DateTimeOffset SubmittedAt)
{
    /// <summary>Gets the sum of the extended prices of all lines.</summary>
    public decimal Total => Lines.Sum(line => line.ExtendedPrice);
}
