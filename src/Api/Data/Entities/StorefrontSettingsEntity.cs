namespace DealerQuoteToOrder.Api.Data.Entities;

/// <summary>The single row of storefront demo flags.</summary>
public sealed class StorefrontSettingsEntity
{
    /// <summary>The only valid primary key value.</summary>
    public const int SingletonId = 1;

    /// <summary>Primary key; always <see cref="SingletonId"/>.</summary>
    public int Id { get; init; } = SingletonId;

    /// <summary>Prices come from the ERP on every request.</summary>
    public required bool RealTimePricing { get; set; }

    /// <summary>Availability comes from the ERP on every request.</summary>
    public required bool RealTimeInventory { get; set; }

    /// <summary>Storefront access mode as it appears on the wire.</summary>
    public required string StorefrontAccess { get; set; }

    /// <summary>Whether the browser exposes WebMCP tools.</summary>
    public required bool EnableWebMcpTools { get; set; }

    /// <summary>The agent kill switch; false makes every agent tool answer a disabled error.</summary>
    public required bool AgentToolsEnabled { get; set; }

    /// <summary>Brand shown in the header.</summary>
    public required string Brand { get; set; }

    /// <summary>Text of the persistent demo badge.</summary>
    public required string DemoBadge { get; set; }
}
