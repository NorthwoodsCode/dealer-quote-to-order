namespace DealerQuoteToOrder.Api.Data.Entities;

/// <summary>Lifecycle of an outbox row.</summary>
public enum OutboxStatus
{
    /// <summary>Waiting for a dispatch attempt.</summary>
    Pending,

    /// <summary>A dispatch attempt is running.</summary>
    Dispatching,

    /// <summary>The ERP accepted everything.</summary>
    Done,

    /// <summary>The ERP rejected the order; it is dead-lettered.</summary>
    Failed,
}

/// <summary>The promise to deliver an order to the ERP, written in the same transaction as the order.</summary>
public sealed class OutboxMessageEntity
{
    /// <summary>The message kind used for order submission.</summary>
    public const string SubmitOrderKind = "SubmitOrder";

    /// <summary>Database identity.</summary>
    public int Id { get; init; }

    /// <summary>The order to deliver.</summary>
    public int OrderId { get; init; }

    /// <summary>Message kind, <see cref="SubmitOrderKind"/>.</summary>
    public required string Kind { get; init; }

    /// <summary>Lifecycle status.</summary>
    public required OutboxStatus Status { get; set; }

    /// <summary>Dispatch attempts that ended in an unavailable ERP.</summary>
    public int Attempts { get; set; }

    /// <summary>When the row was written.</summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>When the last attempt happened.</summary>
    public DateTimeOffset? LastAttemptAt { get; set; }

    /// <summary>Error of the last failed attempt.</summary>
    public string? LastError { get; set; }

    /// <summary>True once Confirm has been sent; the point of no return, saved before the call.</summary>
    public bool ConfirmSent { get; set; }
}
