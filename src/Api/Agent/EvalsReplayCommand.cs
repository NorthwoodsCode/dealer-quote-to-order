using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Erp;

namespace DealerQuoteToOrder.Api.Agent;

/// <summary>
/// The command line mode <c>dotnet run --project src/Api -- evals replay [taskId]</c>: replays the recorded eval tasks in process against
/// a throw-away database and the running ERP mock, prints PASS or FAIL per task and answers with an exit code.
/// </summary>
public static class EvalsReplayCommand
{
    /// <summary>Exit code when every task passed.</summary>
    public const int Passed = 0;

    /// <summary>Exit code when a task failed or the arguments were wrong.</summary>
    public const int Failed = 1;

    /// <summary>Exit code when the ERP mock cannot be reached.</summary>
    public const int ErpUnreachable = 2;

    /// <summary>Reads the optional task id from <c>evals replay [taskId]</c>; false for any other arguments.</summary>
    public static bool TryParse(string[] args, out string? taskId)
    {
        bool matches = args.Length >= 2 && args[0] == "evals" && args[1] == "replay";
        taskId = matches && args.Length >= 3 ? args[2] : null;
        return matches;
    }

    /// <summary>
    /// Settings the run needs: a temporary database, no outbox dispatcher, no inbox watcher and the ERP credentials from
    /// <c>.run/secrets.env</c> when the environment has none. Returns the database file so the caller can delete it.
    /// </summary>
    public static (Dictionary<string, string?> Settings, string DatabasePath) Settings(string contentRoot, IConfiguration configuration)
    {
        string databasePath = Path.Combine(Path.GetTempPath(), $"evals-replay-{Guid.NewGuid():N}.db");
        Dictionary<string, string?> settings = new()
        {
            [DatabaseOptions.PathVariable] = databasePath,
            ["Outbox:Enabled"] = "false",
            ["Edi:WatchInbox"] = "false",
        };
        RunSecrets.AddTo(settings, contentRoot, configuration);
        return (settings, databasePath);
    }

    /// <summary>Runs the tasks, prints a line per task and returns the exit code.</summary>
    public static async Task<int> RunAsync(IServiceProvider services, string? taskId, TextWriter output, CancellationToken cancellationToken)
    {
        EvalTaskCatalog catalog = services.GetRequiredService<EvalTaskCatalog>();
        List<EvalTask> tasks = taskId is null ? [.. catalog.Tasks] : [.. catalog.Tasks.Where(task => task.Id == taskId)];
        if (tasks.Count == 0)
        {
            await output.WriteLineAsync(taskId is null ? $"No eval tasks in {Path.Combine(catalog.Root, "tasks")}." : $"No eval task '{taskId}' in {Path.Combine(catalog.Root, "tasks")}.");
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

        int passed = 0;
        foreach (EvalTask task in tasks)
        {
            await using AsyncServiceScope scope = services.CreateAsyncScope();
            EvalResult result = await scope.ServiceProvider.GetRequiredService<EvalRunner>().RunAsync(task, cancellationToken);
            await output.WriteLineAsync($"{(result.Passed ? "PASS" : "FAIL")}  {task.Id}");
            foreach (string failure in result.Failures)
            {
                await output.WriteLineAsync($"      {failure}");
            }

            passed += result.Passed ? 1 : 0;
        }

        await output.WriteLineAsync($"{passed} of {tasks.Count} tasks passed.");
        return passed == tasks.Count ? Passed : Failed;
    }
}
