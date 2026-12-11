namespace DealerQuoteToOrder.Api.Data.Entities;

/// <summary>One line of a cart.</summary>
public sealed class CartLineEntity
{
    /// <summary>Line id.</summary>
    public required Guid Id { get; init; }

    /// <summary>Owning cart id.</summary>
    public required Guid CartId { get; init; }

    /// <summary>Product SKU.</summary>
    public required string ProductId { get; set; }

    /// <summary>Unit of measure code.</summary>
    public required string Uom { get; set; }

    /// <summary>Quantity in that unit.</summary>
    public required int Qty { get; set; }

    /// <summary>JSON of the line configuration for a configured line; never queried.</summary>
    public string? ConfigurationJson { get; set; }

    /// <summary>Position of the line in the cart, ascending.</summary>
    public required int Position { get; set; }
}
