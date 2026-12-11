using System.Globalization;

namespace DealerQuoteToOrder.Domain.Orders;

/// <summary>Formats and checks web order numbers: <c>W-</c> and six digits.</summary>
public static class WebOrderNumbers
{
    private const string Prefix = "W-";
    private const int Digits = 6;

    /// <summary>Formats a sequence number.</summary>
    /// <param name="sequence">A sequence from 1 to 999999.</param>
    /// <returns>For example <c>W-000042</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The sequence does not fit in six digits.</exception>
    public static string Format(int sequence)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sequence, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sequence, 999_999);
        return Prefix + sequence.ToString("D6", CultureInfo.InvariantCulture);
    }

    /// <summary>Checks the shape of a web order number.</summary>
    /// <param name="value">The text to check.</param>
    /// <returns>True when it is <c>W-</c> followed by exactly six digits.</returns>
    public static bool IsValid(string? value) =>
        value is not null
        && value.Length == Prefix.Length + Digits
        && value.StartsWith(Prefix, StringComparison.Ordinal)
        && value.AsSpan(Prefix.Length).ContainsAnyExceptInRange('0', '9') is false;
}
