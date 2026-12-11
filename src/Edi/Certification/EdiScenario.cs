namespace DealerQuoteToOrder.Edi.Certification;

/// <summary>The seven certification scenarios; the same names the sample fixtures carry.</summary>
public enum EdiScenario
{
    /// <summary>Two lines at contract price.</summary>
    Clean,

    /// <summary>One buyer part number missing from the cross-reference.</summary>
    UnknownItem,

    /// <summary>A clean line, a line in a partner unit the profile converts by a factor (when the partner has one), and a line in an unmapped unit we do not sell.</summary>
    UomMismatch,

    /// <summary>A price beyond the tolerance.</summary>
    PriceVariance,

    /// <summary>The clean order sent a second time.</summary>
    DuplicatePo,

    /// <summary>An SE segment count that is off by one.</summary>
    MalformedEnvelope,

    /// <summary>The clean order written with <c>|</c>, <c>^</c> and <c>'</c>.</summary>
    NonDefaultDelimiters,
}

/// <summary>Spellings of <see cref="EdiScenario"/>.</summary>
public static class EdiScenarioNames
{
    /// <summary>The storefront contract's kebab-case value, for example <c>unknown-item</c>.</summary>
    /// <param name="scenario">The scenario.</param>
    public static string ToWire(this EdiScenario scenario) => scenario switch
    {
        EdiScenario.Clean => "clean",
        EdiScenario.UnknownItem => "unknown-item",
        EdiScenario.UomMismatch => "uom-mismatch",
        EdiScenario.PriceVariance => "price-variance",
        EdiScenario.DuplicatePo => "duplicate-po",
        EdiScenario.MalformedEnvelope => "malformed-envelope",
        _ => "non-default-delimiters",
    };

    /// <summary>Reads the contract's value.</summary>
    /// <param name="wire">The kebab-case name.</param>
    /// <param name="scenario">The scenario when the name is known.</param>
    public static bool TryParse(string? wire, out EdiScenario scenario)
    {
        foreach (EdiScenario candidate in Enum.GetValues<EdiScenario>())
        {
            if (candidate.ToWire() == wire)
            {
                scenario = candidate;
                return true;
            }
        }

        scenario = default;
        return false;
    }
}
