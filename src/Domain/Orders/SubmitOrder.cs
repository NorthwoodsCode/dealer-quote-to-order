using DealerQuoteToOrder.Domain.Carts;

namespace DealerQuoteToOrder.Domain.Orders;

/// <summary>The input of the order submission chain.</summary>
/// <param name="Cart">The cart being ordered.</param>
/// <param name="Source">Channel the order came through.</param>
/// <param name="IdempotencyKey">Key that makes a resubmission return the same order.</param>
/// <param name="PoNumber">The customer's purchase order number.</param>
/// <param name="JobName">Optional job name.</param>
/// <param name="Notes">Optional notes.</param>
/// <param name="CustomerId">Customer code.</param>
/// <param name="ShipToId">Ship-to code.</param>
/// <param name="UserEmail">Email of the submitting user.</param>
public sealed record SubmitOrderParameter(
    Cart Cart,
    OrderSource Source,
    string IdempotencyKey,
    string PoNumber,
    string? JobName,
    string? Notes,
    string CustomerId,
    string ShipToId,
    string UserEmail);

/// <summary>What the order submission chain builds up as it runs.</summary>
public sealed class SubmitOrderResult
{
    /// <summary>Gets or sets the order once one has been created.</summary>
    public Order? Order { get; set; }

    /// <summary>Gets the validation messages the Api turns into a 400.</summary>
    public List<string> Errors { get; } = [];

    /// <summary>Gets or sets a value indicating whether prices were re-confirmed with the ERP at dispatch.</summary>
    public bool PriceConfirmedAtDispatch { get; set; }

    /// <summary>Gets the names of the steps in the order they ran.</summary>
    public List<string> Timeline { get; } = [];

    /// <summary>Gets the cart lines priced by the repricing step, numbered from 1, ready to persist.</summary>
    public List<OrderLine> PricedLines { get; } = [];

    /// <summary>Gets or sets the id of the outbox row that promises delivery of the order to the ERP.</summary>
    public int? OutboxMessageId { get; set; }

    /// <summary>Gets a value indicating whether any step reported an error.</summary>
    public bool Failed => Errors.Count > 0;
}
