namespace DealerQuoteToOrder.Api.Data.Entities;

/// <summary>A catalog product as stored in the database; the seed is the source and a reset reloads it.</summary>
public sealed class ProductEntity
{
    /// <summary>The SKU.</summary>
    public required string Id { get; init; }

    /// <summary>Display name.</summary>
    public required string Name { get; set; }

    /// <summary>Category name as the Domain enum spells it.</summary>
    public required string Category { get; set; }

    /// <summary>Marketing description.</summary>
    public required string Description { get; set; }

    /// <summary>Base unit of measure code.</summary>
    public required string BaseUom { get; set; }

    /// <summary>True when the product is configured rather than stocked.</summary>
    public required bool IsConfigurable { get; set; }

    /// <summary>Configurator model id for a configurable product.</summary>
    public string? ConfiguratorModel { get; set; }

    /// <summary>JSON array of the sellable units; never queried.</summary>
    public required string UnitsJson { get; set; }

    /// <summary>JSON object of display attributes; never queried.</summary>
    public required string AttributesJson { get; set; }
}
