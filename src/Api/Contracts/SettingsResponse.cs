namespace DealerQuoteToOrder.Api.Contracts;

/// <summary><c>Settings</c> in the storefront contract.</summary>
/// <param name="RealTimePricing">Prices come from the ERP on every request.</param>
/// <param name="RealTimeInventory">Availability comes from the ERP on every request.</param>
/// <param name="StorefrontAccess">Access mode name.</param>
/// <param name="EnableWebMcpTools">Whether the browser exposes WebMCP tools.</param>
/// <param name="Brand">Brand shown in the header.</param>
/// <param name="DemoBadge">Text of the persistent demo badge.</param>
public sealed record SettingsResponse(
    bool RealTimePricing,
    bool RealTimeInventory,
    string StorefrontAccess,
    bool EnableWebMcpTools,
    string Brand,
    string DemoBadge);
