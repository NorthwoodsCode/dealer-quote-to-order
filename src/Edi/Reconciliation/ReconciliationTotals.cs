namespace DealerQuoteToOrder.Edi.Reconciliation;

/// <summary>Counts and sums over reconciled lines; pending and ambiguous lines are counted beside the sums so a quiet total cannot hide an unfinished order.</summary>
/// <param name="Compared">Lines with an invoice: matched and differing together.</param>
/// <param name="Differing">Lines whose invoice carries another price.</param>
/// <param name="Pending">Lines of orders with no invoice yet.</param>
/// <param name="Ambiguous">Lines whose order line could not be attributed.</param>
/// <param name="Unmatched">Lines the order does not carry.</param>
/// <param name="Net">Sum of the deltas of the compared lines, signed.</param>
/// <param name="Absolute">Sum of the absolute deltas, so offsetting lines still show.</param>
public sealed record ReconciliationTotals(int Compared, int Differing, int Pending, int Ambiguous, int Unmatched, decimal Net, decimal Absolute)
{
    /// <summary>Totals over the lines; rejected lines count nothing.</summary>
    /// <param name="lines">The reconciled lines.</param>
    public static ReconciliationTotals Of(IEnumerable<ReconciledLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        int compared = 0;
        int differing = 0;
        int pending = 0;
        int ambiguous = 0;
        int unmatched = 0;
        decimal net = 0m;
        decimal absolute = 0m;
        foreach (ReconciledLine line in lines)
        {
            switch (line.Comparison)
            {
                case LineComparison.Matched:
                    compared++;
                    break;
                case LineComparison.Differs:
                    compared++;
                    differing++;
                    net += line.Delta ?? 0m;
                    absolute += Math.Abs(line.Delta ?? 0m);
                    break;
                case LineComparison.Pending:
                    pending++;
                    break;
                case LineComparison.Ambiguous:
                    ambiguous++;
                    break;
                case LineComparison.Unmatched:
                    unmatched++;
                    break;
                case LineComparison.Rejected:
                    break;
            }
        }

        return new ReconciliationTotals(compared, differing, pending, ambiguous, unmatched, net, absolute);
    }
}
