namespace DealerQuoteToOrder.Api.Erp;

/// <summary>A price the ERP quoted.</summary>
/// <param name="ProductId">Product SKU.</param>
/// <param name="Uom">Unit of measure.</param>
/// <param name="Qty">Quantity priced.</param>
/// <param name="UnitPrice">Contract unit price at that quantity.</param>
/// <param name="ExtendedPrice">Line amount.</param>
/// <param name="ListPrice">List price per unit.</param>
/// <param name="Currency">ISO currency code.</param>
public sealed record ErpPrice(string ProductId, string Uom, int Qty, decimal UnitPrice, decimal ExtendedPrice, decimal ListPrice, string Currency);

/// <summary>A quantity break the ERP lists.</summary>
/// <param name="MinQty">Minimum quantity in the requested unit.</param>
/// <param name="UnitPrice">Unit price at or above that quantity.</param>
public sealed record ErpPriceBreak(int MinQty, decimal UnitPrice);

/// <summary>Availability of a product in one warehouse.</summary>
/// <param name="WarehouseId">Warehouse id.</param>
/// <param name="Quantity">Units available, in the base unit.</param>
/// <param name="Uom">The unit the quantity is in.</param>
public sealed record ErpStock(string WarehouseId, int Quantity, string Uom);

/// <summary>The header of a batch order.</summary>
/// <param name="CustomerId">Customer number.</param>
/// <param name="WebOrderNumber">The storefront's order number, carried as the customer reference.</param>
/// <param name="PoNumber">Customer purchase order number.</param>
/// <param name="JobName">Optional job name.</param>
/// <param name="ShipToId">Ship-to id.</param>
/// <param name="WarehouseId">Warehouse that ships the order.</param>
/// <param name="Currency">ISO currency code.</param>
public sealed record ErpBatchHead(string CustomerId, string WebOrderNumber, string PoNumber, string? JobName, string ShipToId, string WarehouseId, string Currency);

/// <summary>One line of a batch order.</summary>
/// <param name="ProductId">Product SKU.</param>
/// <param name="Qty">Quantity in <paramref name="Uom"/>.</param>
/// <param name="Uom">Unit of measure.</param>
/// <param name="UnitPrice">Unit price the storefront quoted.</param>
/// <param name="ProductName">Description sent with the line.</param>
public sealed record ErpBatchLine(string ProductId, int Qty, string Uom, decimal UnitPrice, string ProductName);

/// <summary>A confirmed ERP order as read back.</summary>
/// <param name="OrderNumber">The ERP customer order number.</param>
/// <param name="CustomerId">Customer number.</param>
/// <param name="CustomerOrderRef">The reference the storefront sent, its web order number.</param>
/// <param name="Status">ERP status code.</param>
public sealed record ErpHead(string OrderNumber, string CustomerId, string? CustomerOrderRef, string Status);
