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
