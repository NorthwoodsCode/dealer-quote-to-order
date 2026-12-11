namespace DealerQuoteToOrder.Edi.Labels;

/// <summary>
/// The Serial Shipping Container Code: 18 digits made of an extension digit, a GS1 company prefix, a serial reference that pads the
/// body to 17 digits, and the GS1 mod-10 check digit. One SSCC goes on each pack and travels in the 856's <c>MAN*GM</c> segment.
/// </summary>
public static class Sscc18
{
    /// <summary>Total length including the check digit.</summary>
    public const int Length = 18;

    private const int BodyLength = Length - 1;

    /// <summary>Builds an SSCC-18 from its parts.</summary>
    /// <param name="extensionDigit">The first digit, free for the shipper to use (often the packaging type).</param>
    /// <param name="companyPrefix">The GS1 company prefix, 6 to 12 digits. Synthetic in this demo.</param>
    /// <param name="serialReference">The pack's serial number; it is zero-padded to fill the 17-digit body after the extension digit and the prefix.</param>
    /// <returns>Eighteen digits ending with the check digit.</returns>
    /// <exception cref="ArgumentException">The extension digit is not a digit, the prefix is not 6 to 12 digits, or the serial is negative or does not fit.</exception>
    public static string Build(char extensionDigit, string companyPrefix, long serialReference)
    {
        ArgumentNullException.ThrowIfNull(companyPrefix);
        if (!char.IsAsciiDigit(extensionDigit))
        {
            throw new ArgumentException("The extension digit must be a digit.", nameof(extensionDigit));
        }

        if (companyPrefix.Length is < 6 or > 12 || !companyPrefix.All(char.IsAsciiDigit))
        {
            throw new ArgumentException("The GS1 company prefix must be 6 to 12 digits.", nameof(companyPrefix));
        }

        int serialDigits = BodyLength - 1 - companyPrefix.Length;
        long capacity = (long)Math.Pow(10, serialDigits);
        if (serialReference < 0 || serialReference >= capacity)
        {
            throw new ArgumentException($"The serial reference must be from 0 to {capacity - 1} for a prefix of {companyPrefix.Length} digits.", nameof(serialReference));
        }

        string body = string.Concat(extensionDigit, companyPrefix, serialReference.ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(serialDigits, '0'));
        return body + CheckDigit(body).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Reports whether <paramref name="sscc"/> is 18 digits whose last digit is the check digit of the first 17.</summary>
    /// <param name="sscc">The candidate.</param>
    public static bool IsValid(string? sscc) =>
        sscc is { Length: Length }
        && sscc.All(char.IsAsciiDigit)
        && CheckDigit(sscc.AsSpan(0, BodyLength)) == sscc[BodyLength] - '0';

    /// <summary>
    /// The GS1 mod-10 check digit of a digit string of any length (GTIN-8, -12, -13, -14, GLN, the 17-digit SSCC body).
    /// Starting from the rightmost digit and moving left, multiply the digits by 3, 1, 3, 1, ...; add the products;
    /// the check digit is the smallest number that brings the sum up to a multiple of ten, that is <c>(10 - sum % 10) % 10</c>.
    /// Worked examples pinned by <c>Sscc18Tests</c>: the GS1 manual's GTIN-13 example <c>629104150021</c> gives 3; the published
    /// SSCC examples <c>10614141123456789</c> and <c>10614141192837465</c> both give 7 (sources in <c>docs/PLATFORM_NOTES.md</c>).
    /// </summary>
    /// <param name="digits">The digits without the check digit; at least one, all ASCII digits.</param>
    /// <returns>The check digit, 0 to 9.</returns>
    /// <exception cref="ArgumentException"><paramref name="digits"/> is empty or contains a character that is not a digit.</exception>
    public static int CheckDigit(ReadOnlySpan<char> digits)
    {
        if (digits.IsEmpty)
        {
            throw new ArgumentException("At least one digit is needed.", nameof(digits));
        }

        int sum = 0;
        int weight = 3;
        for (int i = digits.Length - 1; i >= 0; i--)
        {
            if (!char.IsAsciiDigit(digits[i]))
            {
                throw new ArgumentException($"'{digits[i]}' is not a digit.", nameof(digits));
            }

            sum += (digits[i] - '0') * weight;
            weight = weight == 3 ? 1 : 3;
        }

        return (10 - (sum % 10)) % 10;
    }
}
