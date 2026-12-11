namespace DealerQuoteToOrder.Api.Data.Entities;

/// <summary>One line of an order, priced at submit.</summary>
public sealed class OrderLineEntity
{
    /// <summary>Owning order id.</summary>
    public int OrderId { get; init; }

    /// <summary>Line number, from 1.</summary>
    public required int LineNumber { get; init; }

    /// <summary>Product SKU.</summary>
    public required string ProductId { get; init; }

    /// <summary>Product name at submit time.</summary>
    public required string ProductName { get; init; }

    /// <summary>Unit of measure code.</summary>
    public required string Uom { get; init; }

    /// <summary>Quantity in that unit.</summary>
    public required int Qty { get; init; }

    /// <summary>Unit price at submit.</summary>
    public required decimal UnitPrice { get; init; }

    /// <summary>Extended price at submit.</summary>
    public required decimal ExtendedPrice { get; init; }

    /// <summary>The ERP's line number once the line reached the ERP.</summary>
    public string? ErpLineNumber { get; set; }

    /// <summary>JSON of the line configuration for a configured line; never queried.</summary>
    public string? ConfigurationJson { get; init; }
}
