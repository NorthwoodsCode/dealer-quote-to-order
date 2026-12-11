using System.Globalization;

namespace DealerQuoteToOrder.Edi.X12;

/// <summary>How the writers spell numbers and dates, always with the invariant culture.</summary>
internal static class EdiFormat
{
    public static string Whole(long value) => value.ToString(CultureInfo.InvariantCulture);

    public static string Price(decimal value) => value.ToString("0.00##", CultureInfo.InvariantCulture);

    public static string Percent(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    public static string Weight(decimal value) => value.ToString("0.0", CultureInfo.InvariantCulture);

    public static string Date(DateTimeOffset value) => value.UtcDateTime.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

    public static string Time(DateTimeOffset value) => value.UtcDateTime.ToString("HHmm", CultureInfo.InvariantCulture);

    public static string Quantity(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);
}
