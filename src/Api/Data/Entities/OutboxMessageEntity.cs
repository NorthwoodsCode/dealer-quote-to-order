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

    /// <summary>The row is dead-lettered: the ERP rejected the order or every attempt failed. A manual retry puts it back to Pending.</summary>
    Failed,
}

/// <summary>The last ERP step of a delivery whose outcome is recorded; a retry resumes after it.</summary>
public enum OutboxStep
{
    /// <summary>Nothing is recorded yet.</summary>
    None,

    /// <summary>The batch head exists and its number is recorded.</summary>
    HeadCreated,

    /// <summary>Every line is on the batch and its ERP line number is recorded.</summary>
    LinesAdded,

    /// <summary>Confirm is about to be, or has been, sent; its outcome is unknown until the batch is read.</summary>
    ConfirmSent,

    /// <summary>Confirm answered and the ERP order number is recorded.</summary>
    Confirmed,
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

    /// <summary>Dispatch attempts that ended in an unavailable ERP; the dead-letter limit counts these.</summary>
    public int Attempts { get; set; }

    /// <summary>The last ERP step whose outcome is recorded.</summary>
    public OutboxStep Step { get; set; }

    /// <summary>The ERP batch number, recorded as soon as the ERP returned it; a row with one never starts a new batch.</summary>
    public string? ErpBatchNumber { get; set; }

    /// <summary>When the row may be tried again; null means as soon as the dispatcher is free.</summary>
    public DateTimeOffset? NextAttemptAt { get; set; }

    /// <summary>W3C trace id of the submit; every dispatch attempt continues that trace.</summary>
    public string? TraceId { get; init; }

    /// <summary>When the row was written.</summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>When the last attempt happened.</summary>
    public DateTimeOffset? LastAttemptAt { get; set; }

    /// <summary>Error of the last failed attempt.</summary>
    public string? LastError { get; set; }
}
