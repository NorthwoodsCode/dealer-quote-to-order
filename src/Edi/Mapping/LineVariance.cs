namespace DealerQuoteToOrder.Edi.Mapping;

/// <summary>One line whose PO price differed from the contract price, for the variance report.</summary>
/// <param name="PoLineNumber">PO101.</param>
/// <param name="BuyerPartNumber">The <c>BP</c> id.</param>
/// <param name="ProductId">Our item number.</param>
/// <param name="Qty">Quantity in <paramref name="Uom"/>.</param>
/// <param name="Uom">Our unit.</param>
/// <param name="PoUnitPrice">The price the partner sent.</param>
/// <param name="ContractUnitPrice">The contract price.</param>
/// <param name="VariancePercent">Percent difference, two decimals.</param>
/// <param name="DollarImpact">(PO price - contract) x quantity, signed.</param>
/// <param name="Action">One of the <see cref="Partners.VarianceActions"/> values <c>accepted</c>, <c>accept-at-contract</c>, <c>reject-line</c>, <c>hold</c>.</param>
/// <param name="WithinTolerance">True when inside the profile's tolerance.</param>
public sealed record LineVariance(
    string PoLineNumber,
    string BuyerPartNumber,
    string ProductId,
    int Qty,
    string Uom,
    decimal PoUnitPrice,
    decimal ContractUnitPrice,
    decimal VariancePercent,
    decimal DollarImpact,
    string Action,
    bool WithinTolerance);
