using System.Globalization;

namespace DealerQuoteToOrder.Api.Edi;

/// <summary>Where the EDI files live and how the inbox watcher behaves, read from <c>EDI_ROOT</c> and the <c>Edi</c> section.</summary>
public sealed class EdiOptions
{
    /// <summary>Environment variable that overrides the EDI folder.</summary>
    public const string RootVariable = "EDI_ROOT";

    private const string SolutionFile = "DealerQuoteToOrder.slnx";
    private const int DefaultPollMs = 1000;

    /// <summary>The folder that holds <c>partners</c>, <c>fixtures</c>, <c>inbox</c> and <c>outbox</c>.</summary>
    public required string Root { get; init; }

    /// <summary>How often the watcher looks at each partner's inbox.</summary>
    public required TimeSpan PollInterval { get; init; }

    /// <summary>False keeps the watcher from starting.</summary>
    public required bool WatchInbox { get; init; }

    /// <summary>Full path of the variance report query, <c>reports/edi_price_variance.sql</c> by default.</summary>
    public required string VarianceSqlPath { get; init; }

    /// <summary>Folder of the partner profiles and item files.</summary>
    public string PartnersFolder => Path.Combine(Root, "partners");

    /// <summary>Folder of the sample 850 documents.</summary>
    public string FixturesFolder => Path.Combine(Root, "fixtures");

    /// <summary>The inbox folder of a partner.</summary>
    public string InboxFolder(string partnerId) => Path.Combine(Root, "inbox", partnerId);

    /// <summary>The outbox folder of a partner.</summary>
    public string OutboxFolder(string partnerId) => Path.Combine(Root, "outbox", partnerId);

    /// <summary>Reads the options; the root defaults to <c>edi</c> beside <c>DealerQuoteToOrder.slnx</c>, found by walking up from the content root.</summary>
    public static EdiOptions From(IConfiguration configuration, string contentRoot)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        string configured = configuration[RootVariable] ?? string.Empty;
        string root = string.IsNullOrWhiteSpace(configured) ? DefaultRoot(contentRoot) : Path.GetFullPath(configured);
        string? sqlSetting = configuration["Edi:VarianceSqlPath"];
        return new EdiOptions
        {
            Root = root,
            PollInterval = TimeSpan.FromMilliseconds(ReadPositive(configuration["Edi:PollIntervalMs"], DefaultPollMs)),
            WatchInbox = !string.Equals(configuration["Edi:WatchInbox"], "false", StringComparison.OrdinalIgnoreCase),
            VarianceSqlPath = string.IsNullOrWhiteSpace(sqlSetting)
                ? Path.Combine(AppContext.BaseDirectory, "reports", "edi_price_variance.sql")
                : Path.GetFullPath(sqlSetting),
        };
    }

    /// <summary>Walks up from <paramref name="start"/> to the folder that holds the solution file; null when there is none.</summary>
    public static string? FindRepositoryRoot(string start)
    {
        for (DirectoryInfo? directory = new(start); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, SolutionFile)))
            {
                return directory.FullName;
            }
        }

        return null;
    }

    private static string DefaultRoot(string contentRoot) =>
        Path.Combine(FindRepositoryRoot(contentRoot) ?? contentRoot, "edi");

    private static int ReadPositive(string? text, int fallback) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int value) && value > 0 ? value : fallback;
}
