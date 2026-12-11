using Microsoft.Extensions.Primitives;

namespace DealerQuoteToOrder.MockErp.Mi;

/// <summary>The query-string inputs of one transaction call; names are case-sensitive and blank values count as absent.</summary>
public sealed class MiInput
{
    private readonly Dictionary<string, string> values = new(StringComparer.Ordinal);

    /// <summary>Creates the input from the request query.</summary>
    public MiInput(IQueryCollection query)
    {
        foreach (KeyValuePair<string, StringValues> pair in query)
        {
            string value = pair.Value.ToString().Trim();
            if (value.Length > 0)
            {
                values[pair.Key] = value;
            }
        }
    }

    /// <summary>Returns the trimmed value, or null when the field is absent or blank.</summary>
    public string? Get(string name) => values.GetValueOrDefault(name);
}
