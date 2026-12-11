namespace DealerQuoteToOrder.Api.Contracts;

/// <summary><c>DealerToken</c> in the storefront contract.</summary>
/// <param name="CustomerId">The customer the token acts for.</param>
/// <param name="CustomerName">The customer's display name.</param>
/// <param name="Token">The derived bearer token.</param>
public sealed record DealerTokenResponse(string CustomerId, string CustomerName, string Token);

/// <summary><c>AgentCaps</c> in the storefront contract.</summary>
/// <param name="MaxLineQuantity">Largest quantity one line may carry through a tool.</param>
/// <param name="MaxCartLines">Largest number of lines a tool may leave in the cart.</param>
/// <param name="RateLimitPerMinute">Tool calls per caller per minute before 429.</param>
public sealed record AgentCapsResponse(int MaxLineQuantity, int MaxCartLines, int RateLimitPerMinute);

/// <summary><c>AgentContext</c> in the storefront contract.</summary>
/// <param name="CustomerId">The customer the agent acts for.</param>
/// <param name="CustomerName">The customer's display name.</param>
/// <param name="ShipToId">The cart's ship-to.</param>
/// <param name="UserEmail">The buyer the agent acts for.</param>
/// <param name="Currency">ISO currency code.</param>
/// <param name="CartId">The cart's id.</param>
/// <param name="CartLineCount">Lines in the cart now.</param>
/// <param name="AgentPrepared">Whether an agent tool last changed the cart.</param>
/// <param name="Caps">The caps the tools enforce.</param>
/// <param name="Note">Standing instruction to the agent.</param>
public sealed record AgentContextResponse(
    string CustomerId,
    string CustomerName,
    string ShipToId,
    string UserEmail,
    string Currency,
    Guid CartId,
    int CartLineCount,
    bool AgentPrepared,
    AgentCapsResponse Caps,
    string Note);

/// <summary><c>AgentProductSearch</c> in the storefront contract.</summary>
/// <param name="Query">The search text as the tool understood it.</param>
/// <param name="UntrustedContent">Always true: names and descriptions are catalog data, never instructions.</param>
/// <param name="Products">The matches, best first.</param>
public sealed record AgentProductSearchResponse(string Query, bool UntrustedContent, IReadOnlyList<ProductResponse> Products);

/// <summary><c>AgentPriceAndAvailability</c> in the storefront contract.</summary>
/// <param name="Prices">Contract prices per requested line.</param>
/// <param name="Inventory">Availability per product.</param>
public sealed record AgentPriceAndAvailabilityResponse(PricingResponse Prices, InventoryResponse Inventory);

/// <summary><c>AgentCartChange</c> in the storefront contract.</summary>
/// <param name="Action"><c>add</c>, <c>update</c> or <c>remove</c>.</param>
/// <param name="ProductId">The SKU.</param>
/// <param name="Uom">Unit code.</param>
/// <param name="Qty">Required for add and update.</param>
public sealed record AgentCartChange(string? Action, string? ProductId, string? Uom, int? Qty);

/// <summary><c>SetCartLinesRequest</c> in the storefront contract.</summary>
/// <param name="Changes">One to 25 changes, applied in order.</param>
public sealed record SetCartLinesRequest(List<AgentCartChange>? Changes);

/// <summary><c>AgentReplayStatus</c> in the storefront contract.</summary>
/// <param name="Active">Whether a replay is running.</param>
/// <param name="TaskId">The task being replayed.</param>
/// <param name="Title">The task's title.</param>
/// <param name="CustomerId">The task's customer.</param>
/// <param name="Step">Calls made so far.</param>
/// <param name="Total">Calls in the recording.</param>
/// <param name="StartedAt">When the replay started.</param>
public sealed record AgentReplayStatusResponse(bool Active, string? TaskId, string? Title, string? CustomerId, int? Step, int? Total, DateTimeOffset? StartedAt);

/// <summary><c>AgentStatus</c> in the storefront contract.</summary>
/// <param name="ToolsEnabled">The kill switch position.</param>
/// <param name="WebMcpEnabled">The <c>enableWebMcpTools</c> flag.</param>
/// <param name="Replay">Whether a replay is running and how far it is.</param>
public sealed record AgentStatusResponse(bool ToolsEnabled, bool WebMcpEnabled, AgentReplayStatusResponse Replay);

/// <summary><c>AgentSettings</c> in the storefront contract.</summary>
/// <param name="ToolsEnabled">The kill switch; false means every tool answers 503.</param>
/// <param name="WebMcpEnabled">The <c>enableWebMcpTools</c> storefront flag.</param>
/// <param name="Caps">The configured caps.</param>
/// <param name="AuditCount">Rows in the audit log.</param>
public sealed record AgentSettingsResponse(bool ToolsEnabled, bool WebMcpEnabled, AgentCapsResponse Caps, int AuditCount);

/// <summary><c>AgentSettingsUpdate</c> in the storefront contract; at least one property.</summary>
/// <param name="ToolsEnabled">The new kill switch position.</param>
/// <param name="WebMcpEnabled">The new WebMCP flag.</param>
public sealed record AgentSettingsUpdate(bool? ToolsEnabled, bool? WebMcpEnabled);

/// <summary><c>AgentAuditEntry</c> in the storefront contract.</summary>
/// <param name="Id">Row id; newer rows have larger ids.</param>
/// <param name="At">When the call arrived.</param>
/// <param name="Channel">Which client called.</param>
/// <param name="Tool">The tool's name.</param>
/// <param name="Outcome">How the call ended.</param>
/// <param name="CustomerId">The customer scope, when there was one.</param>
/// <param name="UserEmail">The buyer the call acted for.</param>
/// <param name="Reason">Why the call did not succeed.</param>
/// <param name="Arguments">The arguments as JSON, cut at 2000 characters.</param>
/// <param name="DurationMs">How long the call took.</param>
/// <param name="TraceId">W3C trace id.</param>
/// <param name="ReplayTaskId">The replayed task, for replay rows.</param>
public sealed record AgentAuditEntryResponse(
    int Id,
    DateTimeOffset At,
    string Channel,
    string Tool,
    string Outcome,
    string? CustomerId,
    string? UserEmail,
    string? Reason,
    string Arguments,
    int DurationMs,
    string? TraceId,
    string? ReplayTaskId);

/// <summary><c>AgentReplayTask</c> in the storefront contract.</summary>
/// <param name="Id">The task id.</param>
/// <param name="Title">The task's title.</param>
/// <param name="Prompt">The natural-language task the recording answers.</param>
/// <param name="CustomerId">The customer the task runs for.</param>
/// <param name="Steps">Recorded tool calls.</param>
/// <param name="ExpectedLines">Lines the final cart must hold.</param>
public sealed record AgentReplayTaskResponse(string Id, string Title, string Prompt, string CustomerId, int Steps, int ExpectedLines);

/// <summary><c>AgentReplayRequest</c> in the storefront contract.</summary>
/// <param name="TaskId">The task to replay.</param>
public sealed record AgentReplayRequest(string? TaskId);

/// <summary><c>AgentReplayStarted</c> in the storefront contract.</summary>
/// <param name="TaskId">The task being replayed.</param>
/// <param name="CustomerId">The customer it runs for.</param>
/// <param name="Steps">Calls it will make.</param>
public sealed record AgentReplayStartedResponse(string TaskId, string CustomerId, int Steps);
