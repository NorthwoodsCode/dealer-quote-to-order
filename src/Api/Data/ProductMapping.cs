using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Domain.Catalog;

namespace DealerQuoteToOrder.Api.Data;

/// <summary>Converts between the Domain product and its stored row.</summary>
public static class ProductMapping
{
    /// <summary>Builds the stored row of a product.</summary>
    public static ProductEntity ToEntity(Product product) => new()
    {
        Id = product.Id,
        Name = product.Name,
        Category = product.Category.ToString(),
        Description = product.Description,
        BaseUom = product.BaseUom,
        IsConfigurable = product.IsConfigurable,
        ConfiguratorModel = product.ConfiguratorModel,
        UnitsJson = JsonColumns.Write(product.Units),
        AttributesJson = JsonColumns.Write(product.Attributes),
    };

    /// <summary>Rebuilds the Domain product from its stored row.</summary>
    public static Product ToDomain(ProductEntity entity) => new(
        entity.Id,
        entity.Name,
        Enum.Parse<ProductCategory>(entity.Category),
        entity.Description,
        entity.BaseUom,
        JsonColumns.Read<List<UnitOfMeasure>>(entity.UnitsJson),
        entity.IsConfigurable,
        entity.ConfiguratorModel,
        JsonColumns.Read<Dictionary<string, string>>(entity.AttributesJson));
}
