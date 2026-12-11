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
