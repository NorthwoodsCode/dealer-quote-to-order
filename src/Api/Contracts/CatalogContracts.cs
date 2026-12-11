using DealerQuoteToOrder.Domain.Catalog;

namespace DealerQuoteToOrder.Api.Contracts;

/// <summary><c>UnitOfMeasure</c> in the storefront contract.</summary>
/// <param name="Uom">Unit code.</param>
/// <param name="Label">Display label.</param>
/// <param name="Factor">Base units in one of this unit.</param>
public sealed record UnitResponse(string Uom, string Label, int Factor);

/// <summary><c>Product</c> in the storefront contract.</summary>
/// <param name="Id">The SKU.</param>
/// <param name="Name">Display name.</param>
/// <param name="Category">Category in camel case.</param>
/// <param name="Description">Description.</param>
/// <param name="BaseUom">Base unit code.</param>
/// <param name="Units">Sellable units.</param>
/// <param name="IsConfigurable">True for a configured product.</param>
/// <param name="ConfiguratorModel">Configurator model id, when configurable.</param>
/// <param name="Attributes">Display attributes.</param>
public sealed record ProductResponse(
    string Id,
    string Name,
    string Category,
    string Description,
    string BaseUom,
    IReadOnlyList<UnitResponse> Units,
    bool IsConfigurable,
    string? ConfiguratorModel,
    IReadOnlyDictionary<string, string> Attributes)
{
    /// <summary>Shapes a Domain product for the wire.</summary>
    public static ProductResponse From(Product product) => new(
        product.Id,
        product.Name,
        CategoryWire.ToWire(product.Category),
        product.Description,
        product.BaseUom,
        [.. product.Units.Select(unit => new UnitResponse(unit.Uom, unit.Label, unit.Factor))],
        product.IsConfigurable,
        product.ConfiguratorModel,
        product.Attributes);
}

/// <summary><c>ProductPage</c> in the storefront contract.</summary>
/// <param name="Items">The page of products.</param>
/// <param name="Page">Page number from 1.</param>
/// <param name="PageSize">Page size.</param>
/// <param name="Total">Matches across all pages.</param>
public sealed record ProductPageResponse(IReadOnlyList<ProductResponse> Items, int Page, int PageSize, int Total);

/// <summary>Converts the category enum to and from its camel-case wire spelling.</summary>
public static class CategoryWire
{
    /// <summary>Camel-case spelling, such as <c>entryDoors</c>.</summary>
    public static string ToWire(ProductCategory category)
    {
        string name = category.ToString();
        return char.ToLowerInvariant(name[0]) + name[1..];
    }

    /// <summary>Parses the wire spelling, ignoring case; numbers and unknown names fail.</summary>
    public static bool TryParse(string? value, out ProductCategory category)
    {
        category = default;
        return value is not null
            && Enum.GetNames<ProductCategory>().Any(name => string.Equals(name, value, StringComparison.OrdinalIgnoreCase))
            && Enum.TryParse(value, ignoreCase: true, out category);
    }
}
