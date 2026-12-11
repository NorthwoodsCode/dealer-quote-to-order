namespace DealerQuoteToOrder.Api.Data;

/// <summary>Where the SQLite file lives.</summary>
public sealed class DatabaseOptions
{
    /// <summary>Environment variable that overrides the database file path.</summary>
    public const string PathVariable = "DATABASE_PATH";

    /// <summary>Full path of the SQLite database file.</summary>
    public required string Path { get; init; }

    /// <summary>Connection string for the file, creating the directory on first use.</summary>
    public string ConnectionString
    {
        get
        {
            string? directory = System.IO.Path.GetDirectoryName(Path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            return $"Data Source={Path}";
        }
    }

    /// <summary>Resolves the path from configuration, defaulting to a file in the content root.</summary>
    public static DatabaseOptions From(IConfiguration configuration, IHostEnvironment environment)
    {
        string configured = configuration[PathVariable] ?? string.Empty;
        string path = string.IsNullOrWhiteSpace(configured)
            ? System.IO.Path.Combine(environment.ContentRootPath, "northwoods.db")
            : System.IO.Path.GetFullPath(configured);
        return new DatabaseOptions { Path = path };
    }
}
