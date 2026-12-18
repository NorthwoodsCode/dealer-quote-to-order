namespace DealerQuoteToOrder.Edi.Reconciliation;

/// <summary>How a PO line's acknowledged price stands against its invoiced price; the values of <c>EdiComparison</c> in the storefront contract.</summary>
public enum LineComparison
{
    /// <summary>The invoice carries the acknowledged price, to the cent, over the line.</summary>
    Matched,

    /// <summary>The invoice carries another price.</summary>
    Differs,

    /// <summary>The order exists and has no invoice yet.</summary>
    Pending,

    /// <summary>The 855 rejected the line, so there is nothing to compare.</summary>
    Rejected,

    /// <summary>Another PO line shares the product and unit, or the order line's quantity is not this line's, so the order line cannot be attributed.</summary>
    Ambiguous,

    /// <summary>The order carries no line of this product and unit.</summary>
    Unmatched,
}

/// <summary>Wire names of <see cref="LineComparison"/>.</summary>
public static class LineComparisonExtensions
{
    /// <summary>The value of <c>EdiComparison</c> in the storefront contract.</summary>
    /// <param name="comparison">The comparison.</param>
    public static string ToWire(this LineComparison comparison) => comparison switch
    {
        LineComparison.Matched => "matched",
        LineComparison.Differs => "differs",
        LineComparison.Pending => "pending",
        LineComparison.Rejected => "rejected",
        LineComparison.Ambiguous => "ambiguous",
        LineComparison.Unmatched => "unmatched",
        _ => throw new ArgumentOutOfRangeException(nameof(comparison), comparison, "Unknown comparison."),
    };
}
