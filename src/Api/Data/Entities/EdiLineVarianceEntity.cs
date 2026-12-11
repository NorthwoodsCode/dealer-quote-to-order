namespace DealerQuoteToOrder.Api.Data.Entities;

/// <summary>One PO line whose price differed from the contract price; the variance report query reads these rows.</summary>
public sealed class EdiLineVarianceEntity
{
    /// <summary>Database identity.</summary>
    public int Id { get; init; }

    /// <summary>The inbound 850 the line came from.</summary>
    public required int DocumentId { get; init; }

    /// <summary>The trading partner.</summary>
    public required string PartnerId { get; init; }

    /// <summary>The purchase order number.</summary>
    public required string PoNumber { get; init; }

    /// <summary>The order the 850 produced, when it produced one.</summary>
    public int? OrderId { get; init; }

    /// <summary>The PO line number.</summary>
    public required string LineNumber { get; init; }

    /// <summary>The buyer's part number.</summary>
    public required string BuyerPartNumber { get; init; }

    /// <summary>Our product id.</summary>
    public required string ProductId { get; init; }

    /// <summary>Quantity in <see cref="Uom"/>.</summary>
    public required int Qty { get; init; }

    /// <summary>Unit of measure.</summary>
    public required string Uom { get; init; }

    /// <summary>The price on the PO.</summary>
    public required decimal PoUnitPrice { get; init; }

    /// <summary>The contract price.</summary>
    public required decimal ContractUnitPrice { get; init; }

    /// <summary>(PO price - contract price) / contract price, in percent.</summary>
    public required decimal VariancePercent { get; init; }

    /// <summary>(PO price - contract price) x quantity, signed.</summary>
    public required decimal DollarImpact { get; init; }

    /// <summary>accepted, accept-at-contract, reject-line or hold.</summary>
    public required string Action { get; init; }

    /// <summary>True when the difference was inside the partner's tolerance.</summary>
    public required bool WithinTolerance { get; init; }

    /// <summary>When the 850 was received.</summary>
    public required DateTimeOffset ReceivedAt { get; init; }
}
