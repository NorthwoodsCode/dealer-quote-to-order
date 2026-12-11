namespace DealerQuoteToOrder.Edi.Mapping;

/// <summary>One PO line after mapping to our catalog, unit and price.</summary>
/// <param name="PoLineNumber">PO101.</param>
/// <param name="BuyerPartNumber">The <c>BP</c> id, empty when the line had none.</param>
/// <param name="ProductId">Our item number; null for an unknown item.</param>
/// <param name="ProductName">Our display name; null for an unknown item.</param>
/// <param name="Uom">Our unit after the profile's map or a conversion; null when rejected for the unit.</param>
/// <param name="Qty">Quantity in our unit after conversion; for a line rejected before conversion, the PO quantity truncated.</param>
/// <param name="PoUnitPrice">PO104.</param>
/// <param name="ContractUnitPrice">The contract price in <paramref name="Uom"/>; null when no price was looked up.</param>
/// <param name="UnitPrice">The price the line is accepted at; null when rejected.</param>
/// <param name="Status">What happened to the line.</param>
/// <param name="Reason">Why, for any line that is not plainly accepted.</param>
/// <param name="VariancePercent">(PO price - contract) / contract x 100, two decimals; null when no price was looked up.</param>
/// <param name="DollarImpact">(PO price - contract) x <paramref name="Qty"/>, signed, two decimals.</param>
/// <param name="WithinTolerance">True when the variance is inside the profile's tolerance.</param>
/// <param name="PoQty">PO102 as sent, for the 855 to echo on a rejected line.</param>
/// <param name="PoUom">PO103 as sent.</param>
public sealed record MappedLine(
    string PoLineNumber,
    string BuyerPartNumber,
    string? ProductId,
    string? ProductName,
    string? Uom,
    int Qty,
    decimal PoUnitPrice,
    decimal? ContractUnitPrice,
    decimal? UnitPrice,
    LineStatus Status,
    string? Reason,
    decimal? VariancePercent,
    decimal? DollarImpact,
    bool? WithinTolerance,
    decimal PoQty,
    string PoUom);
