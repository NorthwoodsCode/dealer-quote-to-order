namespace DealerQuoteToOrder.Edi.Documents;

/// <summary>One order line as shipped.</summary>
/// <param name="BuyerPartNumber">The partner's part number.</param>
/// <param name="ProductId">Our item number.</param>
/// <param name="Qty">Quantity shipped.</param>
/// <param name="Uom">Our unit.</param>
public sealed record ShipmentLine(string BuyerPartNumber, string ProductId, int Qty, string Uom);
