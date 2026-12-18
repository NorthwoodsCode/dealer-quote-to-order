namespace DealerQuoteToOrder.Edi.Reconciliation;

/// <summary>One acknowledged line against the order and the invoice.</summary>
/// <param name="Line">The line as acknowledged.</param>
/// <param name="OrderUnitPrice">The price the ERP confirmed; null when no order line could be attributed.</param>
/// <param name="InvoicedUnitPrice">The price the 810 carries; null until the order is invoiced.</param>
/// <param name="Comparison">How the two prices stand.</param>
/// <param name="Delta">(acknowledged - invoiced) x quantity, signed, two decimals; null unless <paramref name="Comparison"/> is <see cref="LineComparison.Matched"/> or <see cref="LineComparison.Differs"/>.</param>
public sealed record ReconciledLine(AcknowledgedLine Line, decimal? OrderUnitPrice, decimal? InvoicedUnitPrice, LineComparison Comparison, decimal? Delta);
