namespace DealerQuoteToOrder.Api.Contracts;

/// <summary><c>PricingLine</c> in the storefront contract.</summary>
/// <param name="ProductId">The SKU.</param>
/// <param name="Uom">Unit code.</param>
/// <param name="Qty">Quantity from 1 to 9999; zero when omitted.</param>
public sealed record PricingLineRequest(string? ProductId, string? Uom, int Qty);

/// <summary><c>PricingRequest</c> in the storefront contract.</summary>
/// <param name="Lines">One to 50 lines.</param>
public sealed record PricingRequest(List<PricingLineRequest>? Lines);

/// <summary><c>PriceBreak</c> in the storefront contract.</summary>
/// <param name="MinQty">Minimum quantity in the priced unit.</param>
/// <param name="UnitPrice">Unit price at that quantity.</param>
public sealed record PriceBreakResponse(int MinQty, decimal UnitPrice);

/// <summary><c>PriceResult</c> in the storefront contract.</summary>
/// <param name="ProductId">The SKU.</param>
/// <param name="Uom">Unit code.</param>
/// <param name="Qty">Quantity priced.</param>
/// <param name="UnitPrice">Contract unit price.</param>
/// <param name="ExtendedPrice">Line amount.</param>
/// <param name="ListPrice">List price per unit.</param>
/// <param name="Currency">ISO currency code.</param>
/// <param name="Source"><c>live</c> or <c>stale</c>.</param>
/// <param name="AsOf">When the ERP gave the answer.</param>
/// <param name="Breaks">Quantity breaks, ascending.</param>
public sealed record PriceResultResponse(
    string ProductId,
    string Uom,
    int Qty,
    decimal UnitPrice,
    decimal ExtendedPrice,
    decimal ListPrice,
    string Currency,
    string Source,
    DateTimeOffset AsOf,
    IReadOnlyList<PriceBreakResponse> Breaks);

/// <summary><c>PricingResponse</c> in the storefront contract.</summary>
/// <param name="Results">One result per requested line, in order.</param>
public sealed record PricingResponse(IReadOnlyList<PriceResultResponse> Results);

/// <summary><c>InventoryRequest</c> in the storefront contract.</summary>
/// <param name="ProductIds">One to 50 SKUs.</param>
public sealed record InventoryRequest(List<string?>? ProductIds);

/// <summary><c>WarehouseAvailability</c> in the storefront contract.</summary>
/// <param name="WarehouseId">Warehouse id.</param>
/// <param name="Name">Warehouse name.</param>
/// <param name="Available">Units available.</param>
/// <param name="Uom">The unit of the quantity.</param>
public sealed record WarehouseAvailabilityResponse(string WarehouseId, string Name, int Available, string Uom);

/// <summary><c>InventoryResult</c> in the storefront contract.</summary>
/// <param name="ProductId">The SKU.</param>
/// <param name="Warehouses">Availability per warehouse; empty for a made-to-order product.</param>
/// <param name="Source"><c>live</c> or <c>stale</c>.</param>
/// <param name="AsOf">When the ERP gave the answer.</param>
public sealed record InventoryResultResponse(string ProductId, IReadOnlyList<WarehouseAvailabilityResponse> Warehouses, string Source, DateTimeOffset AsOf);

/// <summary><c>InventoryResponse</c> in the storefront contract.</summary>
/// <param name="Results">One result per requested product, in order.</param>
public sealed record InventoryResponse(IReadOnlyList<InventoryResultResponse> Results);
