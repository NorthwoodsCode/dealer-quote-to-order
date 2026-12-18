namespace DealerQuoteToOrder.Edi.Partners;

/// <summary>
/// The values of a profile's <c>withinTolerancePrice</c>: which unit price the 855 acknowledges for a line whose PO price differs
/// from the contract price inside the tolerance. The order chain reprices every line at the contract price whatever the value, so
/// only <see cref="Contract"/> makes the 855, the order and the 810 agree.
/// </summary>
public static class WithinTolerancePrices
{
    /// <summary>Acknowledge the PO price as written (855 <c>IA</c>); the invoice then bills the contract price the 855 did not name.</summary>
    public const string Po = "po";

    /// <summary>Acknowledge the contract price (855 <c>IP</c>), the price the order carries and the invoice bills.</summary>
    public const string Contract = "contract";

    /// <summary>The value of a profile that leaves the field out: <see cref="Contract"/>.</summary>
    public const string Default = Contract;

    /// <summary>Reports whether <paramref name="value"/> is one of the two values.</summary>
    /// <param name="value">The candidate.</param>
    public static bool IsKnown(string? value) => value is Po or Contract;
}
