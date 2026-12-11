namespace DealerQuoteToOrder.Domain.Catalog;

/// <summary>A sellable catalog item.</summary>
/// <param name="Id">Item number, at most 15 characters (the ERP item field width).</param>
/// <param name="Name">Display name.</param>
/// <param name="Category">Catalog category.</param>
/// <param name="Description">One plain sentence.</param>
/// <param name="BaseUom">The unit prices and stock are held in; its factor is 1.</param>
/// <param name="Units">Units the product is sold in.</param>
/// <param name="IsConfigurable">True when the product is priced through a configurator model.</param>
/// <param name="ConfiguratorModel">The model id when configurable, otherwise null.</param>
/// <param name="Attributes">Display facets such as material, width or color family.</param>
public sealed record Product(
    string Id,
    string Name,
    ProductCategory Category,
    string Description,
    string BaseUom,
    IReadOnlyList<UnitOfMeasure> Units,
    bool IsConfigurable,
    string? ConfiguratorModel,
    IReadOnlyDictionary<string, string> Attributes)
{
    /// <summary>Finds a unit by code.</summary>
    /// <param name="uom">Unit code.</param>
    /// <returns>The matching unit.</returns>
    /// <exception cref="KeyNotFoundException">The product is not sold in that unit.</exception>
    public UnitOfMeasure Unit(string uom) =>
        Units.FirstOrDefault(unit => unit.Uom == uom)
        ?? throw new KeyNotFoundException($"Product '{Id}' is not sold in unit '{uom}'.");

    /// <summary>Reports whether the product is sold in a unit.</summary>
    /// <param name="uom">Unit code.</param>
    /// <returns>True when the unit is offered.</returns>
    public bool Sells(string uom) => Units.Any(unit => unit.Uom == uom);
}
