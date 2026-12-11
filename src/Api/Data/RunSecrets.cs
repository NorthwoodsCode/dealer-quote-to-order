namespace DealerQuoteToOrder.Api.Data;

/// <summary>Reads the ERP credentials <c>dev.sh</c> generated into <c>.run/secrets.env</c>, for the command line modes that run outside it.</summary>
public static class RunSecrets
{
    private const string SecretsFile = ".run/secrets.env";

    /// <summary>
    /// Adds every <c>KEY=value</c> line of the secrets file to the settings, unless the environment already carries the ERP client secret.
    /// A missing file or repository adds nothing.
    /// </summary>
    public static void AddTo(Dictionary<string, string?> settings, string contentRoot, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(configuration);
        if (!string.IsNullOrEmpty(configuration["MOCKERP_CLIENT_SECRET"]) || Edi.EdiOptions.FindRepositoryRoot(contentRoot) is not { } root)
        {
            return;
        }

        string file = Path.Combine(root, SecretsFile);
        if (!File.Exists(file))
        {
            return;
        }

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
