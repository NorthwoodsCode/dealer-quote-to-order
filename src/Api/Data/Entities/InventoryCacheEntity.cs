namespace DealerQuoteToOrder.Api.Data.Entities;

/// <summary>The last ERP availability answer for a product.</summary>
public sealed class InventoryCacheEntity
{
    /// <summary>Product SKU; the key.</summary>
    public required string ProductId { get; init; }

    /// <summary>JSON array of per-warehouse availability; never queried.</summary>
    public required string WarehousesJson { get; set; }

    /// <summary>When the ERP answered.</summary>
    public required DateTimeOffset AsOf { get; set; }
}
