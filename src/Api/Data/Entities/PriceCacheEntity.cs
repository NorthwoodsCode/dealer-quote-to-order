namespace DealerQuoteToOrder.Api.Data.Entities;

/// <summary>The last ERP price answer for a customer, product, unit and quantity.</summary>
public sealed class PriceCacheEntity
{
    /// <summary>Database identity.</summary>
    public int Id { get; init; }

    /// <summary>Customer the price is for.</summary>
    public required string CustomerId { get; init; }

    /// <summary>Product SKU.</summary>
    public required string ProductId { get; init; }

    /// <summary>Unit of measure code.</summary>
    public required string Uom { get; init; }

    /// <summary>Quantity priced.</summary>
    public required int Qty { get; init; }

    /// <summary>Unit price at that quantity.</summary>
    public required decimal UnitPrice { get; set; }

    /// <summary>Extended price.</summary>
    public required decimal ExtendedPrice { get; set; }

    /// <summary>List price for the unit.</summary>
    public required decimal ListPrice { get; set; }

    /// <summary>ISO currency code.</summary>
    public required string Currency { get; set; }

    /// <summary>JSON array of the quantity breaks; never queried.</summary>
    public required string BreaksJson { get; set; }

    /// <summary>When the ERP answered.</summary>
    public required DateTimeOffset AsOf { get; set; }
}
