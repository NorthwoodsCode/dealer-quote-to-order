namespace DealerQuoteToOrder.Domain.Inventory;

/// <summary>Quantity on hand for one product at one warehouse.</summary>
/// <param name="ProductId">Product item number.</param>
/// <param name="WarehouseId">Warehouse code.</param>
/// <param name="Quantity">Quantity available, in base units.</param>
public sealed record StockLevel(string ProductId, string WarehouseId, int Quantity);
