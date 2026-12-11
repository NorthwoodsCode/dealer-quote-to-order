namespace DealerQuoteToOrder.Api.Data.Entities;

/// <summary>One entry of an order's status timeline.</summary>
public sealed class OrderEventEntity
{
    /// <summary>Database identity.</summary>
    public int Id { get; init; }

    /// <summary>Owning order id.</summary>
    public int OrderId { get; init; }

    /// <summary>When the step happened.</summary>
    public required DateTimeOffset At { get; init; }

    /// <summary>Step name.</summary>
    public required string Step { get; init; }

    /// <summary>Plain-language description.</summary>
    public required string Message { get; init; }

    /// <summary>W3C trace id of the request or dispatch that produced the event.</summary>
    public string? TraceId { get; init; }
}
