namespace DealerQuoteToOrder.Edi.Partners;

/// <summary>A partner's map from their part numbers to our catalog items, read from <c>{partner}-items.csv</c>.</summary>
public sealed class ItemCrossReference
{
    private const string Header = "buyerPartNumber,productId,description";

    private readonly Dictionary<string, ItemCrossReferenceEntry> byBuyerPart;

    private ItemCrossReference(List<ItemCrossReferenceEntry> entries)
    {
        Entries = entries;
        byBuyerPart = entries.ToDictionary(entry => entry.BuyerPartNumber, StringComparer.Ordinal);
    }

    /// <summary>The rows in file order.</summary>
    public IReadOnlyList<ItemCrossReferenceEntry> Entries { get; }

    /// <summary>Reads the CSV: a header row <c>buyerPartNumber,productId,description</c>, then one row per item. Fields are trimmed, blank lines are ignored and the description may contain commas.</summary>
    /// <param name="csv">The file text.</param>
    /// <exception cref="PartnerConfigurationException">The header is missing or wrong, a row has fewer than two fields or an empty key, or a buyer part number repeats.</exception>
    public static ItemCrossReference Parse(string csv)
    {
        ArgumentNullException.ThrowIfNull(csv);
        string[] lines = csv.Split('\n');
        int index = 0;
        while (index < lines.Length && lines[index].Trim().Length == 0)
        {
            index++;
        }

        if (index == lines.Length || !string.Equals(lines[index].Trim().Replace(" ", string.Empty, StringComparison.Ordinal), Header, StringComparison.OrdinalIgnoreCase))
        {
            throw new PartnerConfigurationException($"The cross-reference must start with the header '{Header}'.");
        }

        List<ItemCrossReferenceEntry> entries = [];
        HashSet<string> seen = new(StringComparer.Ordinal);
        for (int lineIndex = index + 1; lineIndex < lines.Length; lineIndex++)
        {
            string line = lines[lineIndex].Trim();
            if (line.Length == 0)
            {
                continue;
            }

            string[] fields = line.Split(',', 3);
            if (fields.Length < 2 || fields[0].Trim().Length == 0 || fields[1].Trim().Length == 0)
            {
                throw new PartnerConfigurationException($"Line {lineIndex + 1}: a row needs a buyer part number and a product id.");
            }

            string buyerPart = fields[0].Trim();
            if (!seen.Add(buyerPart))
            {
                throw new PartnerConfigurationException($"Line {lineIndex + 1}: buyer part number '{buyerPart}' appears more than once.");
            }

            entries.Add(new ItemCrossReferenceEntry(buyerPart, fields[1].Trim(), fields.Length > 2 ? fields[2].Trim() : string.Empty));
        }

        return new ItemCrossReference(entries);
    }

    /// <summary>Finds the row for a buyer part number.</summary>
    /// <param name="buyerPartNumber">The partner's part number.</param>
    /// <returns>The row, or null when the part is not in the file.</returns>
    public ItemCrossReferenceEntry? Find(string buyerPartNumber) =>
        byBuyerPart.GetValueOrDefault(buyerPartNumber);
}
