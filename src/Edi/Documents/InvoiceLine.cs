namespace DealerQuoteToOrder.Edi.Documents;

/// <summary>One invoiced line.</summary>
/// <param name="BuyerPartNumber">The partner's part number.</param>
/// <param name="ProductId">Our item number.</param>
/// <param name="Qty">Quantity invoiced.</param>
/// <param name="Uom">Our unit.</param>
/// <param name="UnitPrice">Price per unit.</param>
public sealed record InvoiceLine(string BuyerPartNumber, string ProductId, int Qty, string Uom, decimal UnitPrice);
