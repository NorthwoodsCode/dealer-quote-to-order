using System.Text.Json;
using DealerQuoteToOrder.Api.Edi;

namespace DealerQuoteToOrder.Api.Agent;

/// <summary>The eval tasks found in <c>evals/tasks</c>, loaded once. The folder is <c>EVALS_ROOT</c> when set, otherwise <c>evals</c> in the repository.</summary>
public sealed class EvalTaskCatalog
{
    /// <summary>Environment variable that points at the evals folder.</summary>
    public const string RootVariable = "EVALS_ROOT";

    private static readonly string[] Expectations = ["ok", "rejected", "denied"];
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { ReadCommentHandling = JsonCommentHandling.Skip };

    private readonly Dictionary<string, EvalTask> tasks;

    /// <summary>Loads every <c>tasks/*.json</c> under the folder; a missing folder means no tasks.</summary>
    /// <param name="root">The evals folder.</param>
    /// <exception cref="InvalidDataException">A file is malformed or contradicts its own name or the tool list.</exception>
    public EvalTaskCatalog(string root)
    {
        Root = root;
        string folder = Path.Combine(root, "tasks");
        tasks = Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "*.json").Order(StringComparer.Ordinal).Select(Load).ToDictionary(task => task.Id, StringComparer.Ordinal)
            : [];
    }

    /// <summary>The evals folder in use.</summary>
    public string Root { get; }

    /// <summary>Every task, ordered by id.</summary>
    public IReadOnlyList<EvalTask> Tasks => [.. tasks.Values.OrderBy(task => task.Id, StringComparer.Ordinal)];

    /// <summary>Finds a task by id, or null.</summary>
    public EvalTask? Find(string id) => tasks.GetValueOrDefault(id);

    /// <summary>Reads the evals folder from configuration, falling back to <c>evals</c> in the repository.</summary>
    public static EvalTaskCatalog From(IConfiguration configuration, string contentRoot)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        string configured = configuration[RootVariable] ?? string.Empty;
        string root = string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(EdiOptions.FindRepositoryRoot(contentRoot) ?? contentRoot, "evals")
            : Path.GetFullPath(configured);
        return new EvalTaskCatalog(root);
    }

    private static EvalTask Load(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        EvalTask task;
        try
        {
            task = JsonSerializer.Deserialize<EvalTask>(File.ReadAllText(path), Json) ?? throw new InvalidDataException("the file is empty");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Eval task '{name}' is not valid: {exception.Message}", exception);
        }

        if (task.Id != name)
        {
            throw new InvalidDataException($"Eval task file '{name}' declares id '{task.Id}'; they must match.");
        }

        if (task.Transcript is null or { Count: 0 } || task.ExpectedCart is null)
        {
            throw new InvalidDataException($"Eval task '{name}' needs a transcript and an expectedCart.");
        }

        foreach (EvalStep step in task.Transcript)
        {
            if (!AgentWire.TryParseTool(step.Tool, out _))
            {
                throw new InvalidDataException($"Eval task '{name}' calls unknown tool '{step.Tool}'.");
            }

            if (!Expectations.Contains(step.Expect, StringComparer.Ordinal))
            {
                throw new InvalidDataException($"Eval task '{name}' expects '{step.Expect}'; use ok, rejected or denied.");
            }
        }

        return task;
    }
}
