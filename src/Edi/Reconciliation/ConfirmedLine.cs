namespace DealerQuoteToOrder.Edi.Reconciliation;

/// <summary>One line of the order the 850 produced, at the price the ERP confirmed; the 810 carries that price.</summary>
/// <param name="ProductId">Our item number.</param>
/// <param name="Uom">Unit of measure.</param>
/// <param name="Qty">Quantity in <paramref name="Uom"/>.</param>
/// <param name="UnitPrice">Unit price at submit.</param>
public sealed record ConfirmedLine(string ProductId, string Uom, int Qty, decimal UnitPrice);
