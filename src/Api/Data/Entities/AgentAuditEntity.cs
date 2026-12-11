namespace DealerQuoteToOrder.Api.Data.Entities;

/// <summary>One agent tool call, written whatever its outcome.</summary>
public sealed class AgentAuditEntity
{
    /// <summary>Longest arguments text kept; longer arguments are cut.</summary>
    public const int MaxArgumentsLength = 2000;

    /// <summary>Database identity; newer rows have larger ids.</summary>
    public int Id { get; init; }

    /// <summary>When the call arrived.</summary>
    public required DateTimeOffset At { get; init; }

    /// <summary>Which client called: <c>mcp</c>, <c>webmcp</c>, <c>replay</c> or <c>api</c>.</summary>
    public required string Channel { get; init; }

    /// <summary>The tool's wire name, such as <c>set_cart_lines</c>.</summary>
    public required string Tool { get; init; }

    /// <summary>How the call ended: <c>ok</c>, <c>denied</c>, <c>rejected</c>, <c>disabled</c>, <c>rateLimited</c> or <c>error</c>.</summary>
    public required string Outcome { get; init; }

    /// <summary>The customer the caller was scoped to, when it had one.</summary>
    public string? CustomerId { get; init; }

    /// <summary>The buyer the call acted for.</summary>
    public string? UserEmail { get; init; }

    /// <summary>Why the call was denied, rejected, disabled, limited or failed.</summary>
    public string? Reason { get; init; }

    /// <summary>The call's arguments as JSON, cut at <see cref="MaxArgumentsLength"/> characters.</summary>
    public required string Arguments { get; init; }

    /// <summary>How long the call took in milliseconds.</summary>
    public required int DurationMs { get; init; }

    /// <summary>W3C trace id of the request.</summary>
    public string? TraceId { get; init; }

    /// <summary>The recorded task a replay was running, for replay rows.</summary>
    public string? ReplayTaskId { get; init; }
}
