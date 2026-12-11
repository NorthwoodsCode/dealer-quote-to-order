using System.Globalization;

namespace DealerQuoteToOrder.Edi.X12;

/// <summary>The three control numbers one outbound interchange carries. Callers allocate them; writers only format them.</summary>
/// <param name="Interchange">ISA13 and IEA02.</param>
/// <param name="Group">GS06 and GE02.</param>
/// <param name="Transaction">ST02 and SE02.</param>
public sealed record ControlNumbers(long Interchange, long Group, long Transaction)
{
    /// <summary>The numbers every playground acknowledgment carries: 1, 1, 1.</summary>
    public static ControlNumbers First { get; } = new(1, 1, 1);

    /// <summary>ISA13 and IEA02: nine digits, zero padded.</summary>
    public string InterchangeText => Interchange.ToString("D9", CultureInfo.InvariantCulture);

    /// <summary>GS06 and GE02: at least four digits, zero padded.</summary>
    public string GroupText => Group.ToString("D4", CultureInfo.InvariantCulture);

    /// <summary>ST02 and SE02: at least four digits, zero padded.</summary>
    public string TransactionText => Transaction.ToString("D4", CultureInfo.InvariantCulture);
}
