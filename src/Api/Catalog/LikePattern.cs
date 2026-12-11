namespace DealerQuoteToOrder.Api.Catalog;

/// <summary>Builds SQL LIKE patterns from user text, escaping the wildcard characters with a backslash.</summary>
public static class LikePattern
{
    /// <summary>The escape character to pass to <c>EF.Functions.Like</c>.</summary>
    public const string Escape = "\\";

    /// <summary>A pattern that matches rows containing the text anywhere; <c>%</c>, <c>_</c> and the escape character match themselves.</summary>
    public static string Contains(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return "%" + text.Trim().Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal) + "%";
    }
}
