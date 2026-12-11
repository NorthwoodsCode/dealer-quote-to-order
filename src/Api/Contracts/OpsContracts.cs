namespace DealerQuoteToOrder.Api.Contracts;

/// <summary><c>IntegrationLogEntry</c> in the storefront contract.</summary>
/// <param name="Id">Row id; newer rows have larger ids.</param>
/// <param name="At">When the attempt started.</param>
/// <param name="Direction">Always <c>api-to-erp</c>.</param>
/// <param name="Program">MI program, or <c>oauth</c>, <c>inspection</c> or <c>chaos</c>.</param>
/// <param name="Transaction">MI transaction, or the route name.</param>
/// <param name="Path">Request path without the query.</param>
/// <param name="StatusCode">HTTP status, when a response arrived.</param>
/// <param name="Outcome"><c>ok</c>, <c>error</c>, <c>unavailable</c> or <c>timeout</c>.</param>
/// <param name="ErrorCode">The ERP's business error code when the outcome is <c>error</c>.</param>
/// <param name="Detail">One line of context.</param>
/// <param name="DurationMs">How long the attempt took.</param>
/// <param name="TraceId">W3C trace id of the browser request or the dispatch.</param>
/// <param name="SpanId">W3C span id of the caller.</param>
/// <param name="WebOrderNumber">Set when the call belonged to an order dispatch.</param>
public sealed record IntegrationLogEntryResponse(
    int Id,
    DateTimeOffset At,
    string Direction,
    string Program,
    string Transaction,
    string Path,
    int? StatusCode,
    string Outcome,
    string? ErrorCode,
    string? Detail,
    int DurationMs,
    string TraceId,
    string? SpanId,
    string? WebOrderNumber);

/// <summary><c>OutboxEntry</c> in the storefront contract.</summary>
/// <param name="Id">Outbox row id.</param>
/// <param name="WebOrderNumber">The order being delivered.</param>
/// <param name="CustomerId">The order's customer.</param>
/// <param name="OrderStatus">The order's status.</param>
/// <param name="Status">The row's status.</param>
/// <param name="Step">The last recorded ERP step.</param>
/// <param name="Attempts">Failed attempts so far.</param>
/// <param name="MaxAttempts">Failed attempts after which the row is dead-lettered.</param>
/// <param name="CreatedAt">When the row was written.</param>
/// <param name="LastAttemptAt">When the last attempt started.</param>
/// <param name="NextAttemptAt">When the next attempt is due.</param>
/// <param name="LastError">Error of the last failed attempt.</param>
/// <param name="ErpBatchNumber">The ERP batch number, once recorded.</param>
/// <param name="ErpOrderNumber">The ERP order number, once confirmed.</param>
/// <param name="TraceId">Trace id of the submit.</param>
public sealed record OutboxEntryResponse(
    int Id,
    string WebOrderNumber,
    string CustomerId,
    string OrderStatus,
    string Status,
    string Step,
    int Attempts,
    int MaxAttempts,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastAttemptAt,
    DateTimeOffset? NextAttemptAt,
    string? LastError,
    string? ErpBatchNumber,
    string? ErpOrderNumber,
    string? TraceId);

/// <summary><c>DemoMode</c> in the storefront contract, as sent by the console.</summary>
/// <param name="NaiveRetry">Pre-fix mode on or off; required.</param>
public sealed record DemoModeRequest(bool? NaiveRetry);

/// <summary><c>DemoMode</c> in the storefront contract, as answered.</summary>
/// <param name="NaiveRetry">Whether pre-fix mode is on.</param>
public sealed record DemoModeResponse(bool NaiveRetry);
