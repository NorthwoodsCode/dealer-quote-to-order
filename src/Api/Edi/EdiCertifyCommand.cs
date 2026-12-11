using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Erp;

namespace DealerQuoteToOrder.Api.Edi;

/// <summary>
/// The command line mode <c>dotnet run --project src/Api -- edi certify BIGBOX</c>: runs the partner's seven scenarios against a throw-away
/// database and the running ERP mock, prints a table and answers with an exit code.
/// </summary>
public static class EdiCertifyCommand
{
    /// <summary>Exit code when every scenario passed.</summary>
    public const int Passed = 0;

    /// <summary>Exit code when a scenario failed or the arguments were wrong.</summary>
    public const int Failed = 1;

    /// <summary>Exit code when the ERP mock cannot be reached.</summary>
    public const int ErpUnreachable = 2;

    private const string SecretsFile = ".run/secrets.env";

    /// <summary>Reads the partner id from <c>edi certify {partner}</c>; false for any other arguments.</summary>
    public static bool TryParse(string[] args, out string? partnerId)
    {
        bool matches = args.Length >= 2 && args[0] == "edi" && args[1] == "certify";
        partnerId = matches && args.Length >= 3 ? args[2] : null;
        return matches;
    }

    /// <summary>
    /// Settings the certification run needs: a temporary database, no outbox dispatcher, no inbox watcher, and the ERP credentials from
    /// <c>.run/secrets.env</c> when the environment has none, and a temporary EDI root with copies of the partners and fixtures so
    /// nothing is written next to the real outbox. Returns the database file and the folder so the caller can delete them.
    /// </summary>
    public static (Dictionary<string, string?> Settings, string DatabasePath, string WorkFolder) Settings(string contentRoot, IConfiguration configuration)
    {
        string stamp = Guid.NewGuid().ToString("N");
        string databasePath = Path.Combine(Path.GetTempPath(), $"edi-certify-{stamp}.db");
        string workFolder = Path.Combine(Path.GetTempPath(), $"edi-certify-{stamp}");
        CopyPartnersAndFixtures(EdiOptions.From(configuration, contentRoot).Root, workFolder);
        Dictionary<string, string?> settings = new()
        {
            [DatabaseOptions.PathVariable] = databasePath,
            [EdiOptions.RootVariable] = workFolder,
            ["Outbox:Enabled"] = "false",
            ["Edi:WatchInbox"] = "false",
        };

        if (string.IsNullOrEmpty(configuration["MOCKERP_CLIENT_SECRET"]) && EdiOptions.FindRepositoryRoot(contentRoot) is { } root)
        {
            string file = Path.Combine(root, SecretsFile);
            if (File.Exists(file))
            {
                foreach (string line in File.ReadAllLines(file))
                {
                    int split = line.IndexOf('=', StringComparison.Ordinal);
                    if (split > 0 && !line.StartsWith('#'))
                    {
                        settings[line[..split].Trim()] = line[(split + 1)..].Trim();
                    }
                }
            }
        }

        return (settings, databasePath, workFolder);
    }

    /// <summary>
    /// Copies the partner profiles, cross-references and fixtures into a folder of their own, so the run's acknowledgments land in a
    /// temporary outbox and never next to the real partner's files with control numbers that restart at one.
    /// </summary>
    private static void CopyPartnersAndFixtures(string liveRoot, string workFolder)
    {
        foreach (string name in new[] { "partners", "fixtures" })
        {
            string source = Path.Combine(liveRoot, name);
            if (!Directory.Exists(source))
            {
                continue;
            }

            string target = Path.Combine(workFolder, name);
            Directory.CreateDirectory(target);
            foreach (string file in Directory.EnumerateFiles(source))
            {
                File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
            }
        }
    }

    /// <summary>Runs the scenarios, prints the table and returns the exit code.</summary>
    public static async Task<int> RunAsync(IServiceProvider services, string? partnerId, TextWriter output, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(partnerId))
        {
            await output.WriteLineAsync("Usage: dotnet run --project src/Api -- edi certify <partnerId>");
            return Failed;
        }

        PartnerDirectory directory = services.GetRequiredService<PartnerDirectory>();
        if (directory.Find(partnerId) is null)
        {
            await output.WriteLineAsync($"No partner '{partnerId}' in {services.GetRequiredService<EdiOptions>().PartnersFolder}.");
            return Failed;
        }

        try
        {
            await using AsyncServiceScope probe = services.CreateAsyncScope();
            await probe.ServiceProvider.GetRequiredService<IErpClient>().GetChaosAsync(cancellationToken);
        }
        catch (ErpUnavailableException)
        {
            await output.WriteLineAsync($"The ERP mock did not answer at {services.GetRequiredService<ErpOptions>().BaseAddress}. Start it with ./dev.sh and try again.");
            return ErpUnreachable;
        }

        IReadOnlyList<CertificationRow> rows = await services.GetRequiredService<EdiCertifier>().RunAsync(partnerId, cancellationToken);
        int width = Math.Max(rows.Max(row => row.Expected.Length), "Expected".Length);
        await output.WriteLineAsync($"Certification of {partnerId}");
        await output.WriteLineAsync($"{"Scenario",-22} | {"Expected".PadRight(width)} | {"Actual".PadRight(width)} | Result");
        foreach (CertificationRow row in rows)
        {
            await output.WriteLineAsync($"{row.Scenario,-22} | {row.Expected.PadRight(width)} | {row.Actual.PadRight(width)} | {(row.Passed ? "PASS" : "FAIL")}");
        }

        int passed = rows.Count(row => row.Passed);
        await output.WriteLineAsync($"{passed} of {rows.Count} scenarios passed.");
        return passed == rows.Count ? Passed : Failed;
    }
}
