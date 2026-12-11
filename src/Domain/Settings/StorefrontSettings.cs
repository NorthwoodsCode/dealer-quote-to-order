namespace DealerQuoteToOrder.Domain.Settings;

/// <summary>Demo flags that drive storefront behaviour. Seeded, editable from the ops console in later milestones.</summary>
/// <param name="RealTimePricing">Prices come from the ERP (through the cache) rather than from the catalog.</param>
/// <param name="RealTimeInventory">Availability comes from the ERP.</param>
/// <param name="StorefrontAccess">Who may see prices and add to cart.</param>
/// <param name="EnableWebMcpTools">Register WebMCP tools from the storefront page when the browser supports them.</param>
/// <param name="AgentToolsEnabled">Kill switch for the agent tool layer; false makes every tool answer a disabled error.</param>
/// <param name="Brand">Brand shown in the header.</param>
/// <param name="DemoBadge">Text of the persistent header badge.</param>
public sealed record StorefrontSettings(
    bool RealTimePricing,
    bool RealTimeInventory,
    StorefrontAccess StorefrontAccess,
    bool EnableWebMcpTools,
    bool AgentToolsEnabled,
    string Brand,
    string DemoBadge);
