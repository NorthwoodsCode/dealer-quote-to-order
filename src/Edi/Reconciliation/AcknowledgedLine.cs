namespace DealerQuoteToOrder.Edi.Reconciliation;

/// <summary>One PO line as the 855 acknowledged it: what the comparison needs, wherever the mapping is stored.</summary>
/// <param name="PoLineNumber">PO101.</param>
/// <param name="ProductId">Our item number; null for an unknown item.</param>
/// <param name="Uom">Our unit after the profile's map or a conversion; null when the line was rejected for the unit.</param>
/// <param name="Qty">Quantity in <paramref name="Uom"/>.</param>
/// <param name="UnitPrice">The price the line was accepted at; null when the 855 rejected it.</param>
public sealed record AcknowledgedLine(string PoLineNumber, string? ProductId, string? Uom, int Qty, decimal? UnitPrice);
