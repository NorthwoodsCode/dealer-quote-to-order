using System.Text.Json;

namespace DealerQuoteToOrder.Api.Edi;

/// <summary>One sample 850 from <c>EDI_ROOT/fixtures</c>.</summary>
/// <param name="Name">File name without extension.</param>
/// <param name="PartnerId">The partner the document is addressed from.</param>
/// <param name="Scenario">The certification scenario it shows.</param>
/// <param name="Title">What it demonstrates.</param>
/// <param name="Content">The document text.</param>
public sealed record EdiFixtureEntry(string Name, string PartnerId, string Scenario, string Title, string Content);

/// <summary>Reads the committed sample documents listed in <c>fixtures.json</c>.</summary>
public sealed class FixtureCatalog(EdiOptions options)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Every fixture in manifest order; empty when the manifest is missing.</summary>
    public IReadOnlyList<EdiFixtureEntry> All()
    {
        string manifest = Path.Combine(options.FixturesFolder, "fixtures.json");
        if (!File.Exists(manifest))
        {
            return [];
        }

        List<ManifestEntry> entries = JsonSerializer.Deserialize<List<ManifestEntry>>(File.ReadAllText(manifest), Json) ?? [];
        return [.. entries.Select(entry => new EdiFixtureEntry(
            entry.Name,
            entry.PartnerId,
            entry.Scenario,
            entry.Title,
            File.ReadAllText(Path.Combine(options.FixturesFolder, Path.GetFileName(entry.File)))))];
    }

    /// <summary>Finds a fixture by name; null when there is none.</summary>
    public EdiFixtureEntry? Find(string name) =>
        All().FirstOrDefault(fixture => string.Equals(fixture.Name, name, StringComparison.Ordinal));

    private sealed record ManifestEntry(string Name, string PartnerId, string Scenario, string Title, string File);
}
