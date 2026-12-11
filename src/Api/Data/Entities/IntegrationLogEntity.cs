namespace DealerQuoteToOrder.Api.Data.Entities;

/// <summary>One HTTP attempt the Api made to the ERP, recorded by the ERP client's log handler.</summary>
public sealed class IntegrationLogEntity
{
    /// <summary>Database identity; newer rows have larger ids.</summary>
    public int Id { get; init; }

    /// <summary>When the attempt started.</summary>
    public required DateTimeOffset At { get; init; }

    /// <summary>Direction of the call; always <see cref="ApiToErp"/> in this milestone.</summary>
    public required string Direction { get; init; }

    /// <summary>MI program, or <c>oauth</c>, <c>inspection</c> or <c>chaos</c> for the mock's own routes.</summary>
    public required string Program { get; init; }

    /// <summary>MI transaction, or the route name for non-MI calls.</summary>
    public required string Transaction { get; init; }

    /// <summary>Request path without the query.</summary>
    public required string Path { get; init; }

    /// <summary>HTTP status, when a response arrived.</summary>
    public int? StatusCode { get; init; }

    /// <summary>How the attempt ended: <c>ok</c>, <c>error</c>, <c>unavailable</c> or <c>timeout</c>.</summary>
    public required string Outcome { get; init; }

    /// <summary>The ERP's business error code when <see cref="Outcome"/> is <c>error</c>.</summary>
    public string? ErrorCode { get; init; }

    /// <summary>One line of context, such as the error message or the reason no response arrived.</summary>
    public string? Detail { get; init; }

    /// <summary>How long the attempt took.</summary>
    public required int DurationMs { get; init; }

    /// <summary>W3C trace id of the browser request or the dispatch that made the call.</summary>
    public required string TraceId { get; init; }

    /// <summary>W3C span id of the activity that made the call.</summary>
    public string? SpanId { get; init; }

    /// <summary>The web order number, when the call belonged to an order dispatch.</summary>
    public string? WebOrderNumber { get; init; }

    /// <summary>The only direction recorded so far.</summary>
    public const string ApiToErp = "api-to-erp";
}
