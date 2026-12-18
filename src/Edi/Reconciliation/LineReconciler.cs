namespace DealerQuoteToOrder.Edi.Reconciliation;

/// <summary>
/// Compares the price each PO line was acknowledged at with the price the order carries, which is the price the 810 invoices.
/// Lines are attributed by product and unit, because that is all an order line keeps of the PO line it came from; the cart merges
/// plain lines of one product and unit, so two such PO lines are ambiguous rather than apportioned. An absent invoice is pending,
/// never a zero.
/// </summary>
public static class LineReconciler
{
    /// <summary>Reconciles the lines, in the order given.</summary>
    /// <param name="acknowledged">The PO lines as the 855 acknowledged them.</param>
    /// <param name="confirmed">The order's lines.</param>
    /// <param name="invoiced">True when the order has been invoiced.</param>
    public static IReadOnlyList<ReconciledLine> Reconcile(IReadOnlyList<AcknowledgedLine> acknowledged, IReadOnlyList<ConfirmedLine> confirmed, bool invoiced)
    {
        ArgumentNullException.ThrowIfNull(acknowledged);
        ArgumentNullException.ThrowIfNull(confirmed);
        HashSet<(string ProductId, string Uom)> shared = [.. acknowledged
            .Where(line => line.UnitPrice is not null && line.ProductId is not null && line.Uom is not null)
            .GroupBy(line => (line.ProductId!, line.Uom!))
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)];
        return [.. acknowledged.Select(line => Reconcile(line, confirmed, invoiced, shared))];
    }

    private static ReconciledLine Reconcile(AcknowledgedLine line, IReadOnlyList<ConfirmedLine> confirmed, bool invoiced, HashSet<(string ProductId, string Uom)> shared)
    {
        if (line.UnitPrice is not { } acknowledged || line.ProductId is null || line.Uom is null)
        {
            return new ReconciledLine(line, null, null, LineComparison.Rejected, null);
        }

        if (shared.Contains((line.ProductId, line.Uom)))
        {
            return new ReconciledLine(line, null, null, LineComparison.Ambiguous, null);
        }

        List<ConfirmedLine> matches = [.. confirmed.Where(candidate => candidate.ProductId == line.ProductId && candidate.Uom == line.Uom)];
        if (matches.Count == 0)
        {
            return new ReconciledLine(line, null, null, LineComparison.Unmatched, null);
        }

        if (matches.Count > 1 || matches[0].Qty != line.Qty)
        {
            return new ReconciledLine(line, null, null, LineComparison.Ambiguous, null);
        }

        decimal order = matches[0].UnitPrice;
        if (!invoiced)
        {
            return new ReconciledLine(line, order, null, LineComparison.Pending, null);
        }

        decimal delta = Math.Round((acknowledged - order) * line.Qty, 2, MidpointRounding.ToEven);
        return new ReconciledLine(line, order, order, delta == 0m ? LineComparison.Matched : LineComparison.Differs, delta);
    }
}
