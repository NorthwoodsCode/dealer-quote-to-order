namespace DealerQuoteToOrder.Edi.Envelope;

/// <summary>The 997 outcome of a transaction set, a group or a whole interchange.</summary>
public enum ValidationStatus
{
    /// <summary>AK501 or AK901 <c>A</c>.</summary>
    Accepted,

    /// <summary>AK501 or AK901 <c>E</c>: accepted, errors noted.</summary>
    AcceptedWithErrors,

    /// <summary>AK501 or AK901 <c>R</c>.</summary>
    Rejected,
}

/// <summary>Spellings of <see cref="ValidationStatus"/>.</summary>
public static class ValidationStatusExtensions
{
    /// <summary>The single-letter code written to AK501 and AK901.</summary>
    /// <param name="status">The status.</param>
    public static string ToCode(this ValidationStatus status) => status switch
    {
        ValidationStatus.Accepted => "A",
        ValidationStatus.AcceptedWithErrors => "E",
        _ => "R",
    };

    /// <summary>The storefront contract's value: <c>accepted</c>, <c>accepted-with-errors</c> or <c>rejected</c>.</summary>
    /// <param name="status">The status.</param>
    public static string ToWire(this ValidationStatus status) => status switch
    {
        ValidationStatus.Accepted => "accepted",
        ValidationStatus.AcceptedWithErrors => "accepted-with-errors",
        _ => "rejected",
    };
}
