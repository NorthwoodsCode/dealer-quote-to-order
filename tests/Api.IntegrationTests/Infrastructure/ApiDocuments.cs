namespace DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

/// <summary>Wire shape of <c>UnitOfMeasure</c>.</summary>
public sealed record UnitDocument(string Uom, string Label, int Factor);

/// <summary>Wire shape of <c>Product</c>.</summary>
public sealed record ProductDocument(
    string Id,
    string Name,
    string Category,
    string Description,
    string BaseUom,
    List<UnitDocument> Units,
    bool IsConfigurable,
    string? ConfiguratorModel,
    Dictionary<string, string> Attributes);

/// <summary>Wire shape of <c>ProductPage</c>.</summary>
public sealed record ProductPageDocument(List<ProductDocument> Items, int Page, int PageSize, int Total);

/// <summary>Wire shape of <c>PriceBreak</c>.</summary>
public sealed record PriceBreakDocument(int MinQty, decimal UnitPrice);

/// <summary>Wire shape of <c>PriceResult</c>.</summary>
public sealed record PriceResultDocument(
    string ProductId,
    string Uom,
    int Qty,
    decimal UnitPrice,
    decimal ExtendedPrice,
    decimal? ListPrice,
    string Currency,
    string Source,
    DateTimeOffset AsOf,
    List<PriceBreakDocument>? Breaks);

/// <summary>Wire shape of <c>PricingResponse</c>.</summary>
public sealed record PricingResponseDocument(List<PriceResultDocument> Results);

/// <summary>Wire shape of <c>WarehouseAvailability</c>.</summary>
public sealed record WarehouseAvailabilityDocument(string WarehouseId, string Name, int Available, string Uom);

/// <summary>Wire shape of <c>InventoryResult</c>.</summary>
public sealed record InventoryResultDocument(string ProductId, List<WarehouseAvailabilityDocument> Warehouses, string Source, DateTimeOffset AsOf);

/// <summary>Wire shape of <c>InventoryResponse</c>.</summary>
public sealed record InventoryResponseDocument(List<InventoryResultDocument> Results);

/// <summary>Wire shape of <c>OptionValue</c>.</summary>
public sealed record OptionValueDocument(string Value, string Label);

/// <summary>Wire shape of <c>OptionDefinition</c>.</summary>
public sealed record OptionDefinitionDocument(string Id, string Label, List<OptionValueDocument> Values, string DefaultValue);

/// <summary>Wire shape of <c>RuleDefinition</c>.</summary>
public sealed record RuleDefinitionDocument(string Id, string Kind, string Description);

/// <summary>Wire shape of <c>ConfiguratorSchema</c>.</summary>
public sealed record ConfiguratorSchemaDocument(
    string Model,
    string Name,
    string BaseProductId,
    List<OptionDefinitionDocument> Options,
    List<RuleDefinitionDocument> Rules,
    Dictionary<string, decimal> Constants);

/// <summary>Wire shape of <c>Violation</c>.</summary>
public sealed record ViolationDocument(string RuleId, string Message, List<string> OptionIds);

/// <summary>Wire shape of <c>PriceAdder</c>.</summary>
public sealed record PriceAdderDocument(string RuleId, string Label, decimal Amount);

/// <summary>Wire shape of <c>ConfiguredPrice</c>.</summary>
public sealed record ConfiguredPriceDocument(
    decimal Base,
    List<PriceAdderDocument> Adders,
    decimal ContractAdjustment,
    decimal Total,
    string Currency,
    string Source,
    DateTimeOffset AsOf);

/// <summary>Wire shape of <c>ConfigurationResult</c>.</summary>
public sealed record ConfigurationResultDocument(
    string Model,
    bool Valid,
    List<ViolationDocument> Violations,
    Dictionary<string, string> Derived,
    List<System.Text.Json.JsonElement> Bom,
    ConfiguredPriceDocument? Price,
    int LeadTimeDays);

/// <summary>Wire shape of <c>LineConfiguration</c>.</summary>
public sealed record LineConfigurationDocument(string Model, Dictionary<string, string> Selections, Dictionary<string, string> Derived, decimal AdderTotal, int LeadTimeDays);

/// <summary>Wire shape of <c>CartLine</c>.</summary>
public sealed record CartLineDocument(
    Guid Id,
    string ProductId,
    string ProductName,
    string Uom,
    int Qty,
    decimal? UnitPrice,
    decimal? ExtendedPrice,
    string? PriceSource,
    LineConfigurationDocument? Configuration);

/// <summary>Wire shape of <c>Cart</c>.</summary>
public sealed record CartDocument(
    Guid Id,
    string CustomerId,
    string ShipToId,
    string Currency,
    List<CartLineDocument> Lines,
    decimal? Subtotal,
    DateTimeOffset? PriceAsOf,
    DateTimeOffset UpdatedAt,
    bool AgentPrepared = false,
    DateTimeOffset? AgentPreparedAt = null);

/// <summary>Wire shape of <c>OrderSubmitted</c>.</summary>
public sealed record OrderSubmittedDocument(string WebOrderNumber, string Status, string? ErpOrderNumber, bool PriceConfirmedAtDispatch);

/// <summary>Wire shape of <c>OrderSummary</c>.</summary>
public sealed record OrderSummaryDocument(
    string WebOrderNumber,
    string Status,
    string PoNumber,
    string? JobName,
    string Source,
    string? ErpOrderNumber,
    decimal Total,
    string Currency,
    DateTimeOffset SubmittedAt);

/// <summary>Wire shape of <c>OrderLine</c>.</summary>
public sealed record OrderLineDocument(
    int LineNumber,
    string ProductId,
    string ProductName,
    string Uom,
    int Qty,
    decimal UnitPrice,
    decimal ExtendedPrice,
    string? ErpLineNumber,
    LineConfigurationDocument? Configuration);

/// <summary>Wire shape of <c>TimelineEvent</c>.</summary>
public sealed record TimelineEventDocument(DateTimeOffset At, string Step, string Message, string? TraceId);

/// <summary>Wire shape of <c>Order</c>.</summary>
public sealed record OrderDocument(
    string WebOrderNumber,
    string Status,
    string Source,
    string PoNumber,
    string? JobName,
    string? Notes,
    NamedReferenceDocument Customer,
    NamedReferenceDocument ShipTo,
    List<OrderLineDocument> Lines,
    decimal Total,
    string Currency,
    string? ErpOrderNumber,
    string? ErpBatchNumber,
    bool PriceConfirmedAtDispatch,
    string? PartnerId,
    ShipmentDocument? Shipment,
    InvoiceDocument? Invoice,
    DateTimeOffset SubmittedAt,
    List<TimelineEventDocument> Timeline);

/// <summary>Wire shape of <c>OrderShipment</c>.</summary>
public sealed record ShipmentDocument(DateTimeOffset ShippedAt, string Carrier, string? CarrierName, string BillOfLading, int PackCount, List<string>? Ssccs);

/// <summary>Wire shape of <c>OrderInvoice</c>.</summary>
public sealed record InvoiceDocument(DateTimeOffset InvoicedAt, string InvoiceNumber, decimal Amount, string Currency);

/// <summary>Wire shape of <c>IntegrationLogEntry</c>.</summary>
public sealed record IntegrationLogEntryDocument(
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

/// <summary>Wire shape of <c>OutboxEntry</c>.</summary>
public sealed record OutboxEntryDocument(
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

/// <summary>Wire shape of <c>DemoMode</c>.</summary>
public sealed record DemoModeDocument(bool NaiveRetry);

/// <summary>Wire shape of <c>DealerToken</c>.</summary>
public sealed record DealerTokenDocument(string CustomerId, string CustomerName, string Token);

/// <summary>Wire shape of <c>AgentCaps</c>.</summary>
public sealed record AgentCapsDocument(int MaxLineQuantity, int MaxCartLines, int RateLimitPerMinute);

/// <summary>Wire shape of <c>AgentContext</c>.</summary>
public sealed record AgentContextDocument(
    string CustomerId,
    string CustomerName,
    string ShipToId,
    string UserEmail,
    string Currency,
    Guid CartId,
    int CartLineCount,
    bool AgentPrepared,
    AgentCapsDocument Caps,
    string Note);

/// <summary>Wire shape of <c>AgentProductSearch</c>.</summary>
public sealed record AgentProductSearchDocument(string Query, bool UntrustedContent, List<ProductDocument> Products);

/// <summary>Wire shape of <c>AgentPriceAndAvailability</c>.</summary>
public sealed record AgentPriceAndAvailabilityDocument(PricingResponseDocument Prices, InventoryResponseDocument Inventory);

/// <summary>Wire shape of <c>AgentReplayStatus</c>.</summary>
public sealed record AgentReplayStatusDocument(bool Active, string? TaskId, string? Title, string? CustomerId, int? Step, int? Total, DateTimeOffset? StartedAt);

/// <summary>Wire shape of <c>AgentStatus</c>.</summary>
public sealed record AgentStatusDocument(bool ToolsEnabled, bool WebMcpEnabled, AgentReplayStatusDocument Replay);

/// <summary>Wire shape of <c>AgentSettings</c>.</summary>
public sealed record AgentSettingsDocument(bool ToolsEnabled, bool WebMcpEnabled, AgentCapsDocument Caps, int AuditCount);

/// <summary>Wire shape of <c>AgentAuditEntry</c>.</summary>
public sealed record AgentAuditEntryDocument(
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

/// <summary>Wire shape of <c>AgentReplayTask</c>.</summary>
public sealed record AgentReplayTaskDocument(string Id, string Title, string Prompt, string CustomerId, int Steps, int ExpectedLines);

/// <summary>Wire shape of <c>AgentReplayStarted</c>.</summary>
public sealed record AgentReplayStartedDocument(string TaskId, string CustomerId, int Steps);
