namespace DealerQuoteToOrder.Edi.Partners;

/// <summary>The values of a profile's <c>priceVarianceAction</c>, and the action a variance row records for a line inside tolerance.</summary>
public static class VarianceActions
{
    /// <summary>Accept the line at the contract price (855 <c>IP</c>).</summary>
    public const string AcceptAtContract = "accept-at-contract";

    /// <summary>Reject the line (855 <c>IR</c>).</summary>
    public const string RejectLine = "reject-line";

    /// <summary>Hold the whole document for review: no order, no 855.</summary>
    public const string Hold = "hold";

    /// <summary>The action recorded for a line whose price differs but is inside the tolerance: accepted, at the price the profile's <c>withinTolerancePrice</c> names.</summary>
    public const string Accepted = "accepted";

    /// <summary>Reports whether <paramref name="value"/> is one of the three profile actions.</summary>
    /// <param name="value">The candidate.</param>
    public static bool IsProfileAction(string? value) => value is AcceptAtContract or RejectLine or Hold;
}
