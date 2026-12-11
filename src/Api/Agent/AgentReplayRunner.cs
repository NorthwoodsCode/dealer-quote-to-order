using System.Security.Claims;
using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Data;

namespace DealerQuoteToOrder.Api.Agent;

/// <summary>
/// Runs a recorded tool sequence in the background as the demo fallback: one call at a time, with a pause so an audience can follow,
/// through the same tool layer and as the task's customer, with channel <c>replay</c>. One replay at a time. It works on the live
/// database and does not reset it; the operator resets first.
/// </summary>
public sealed class AgentReplayRunner(IServiceScopeFactory scopes, AgentOptions options, TimeProvider clock, ILogger<AgentReplayRunner> logger)
{
    private readonly Lock gate = new();
    private EvalTask? current;
    private int step;
    private DateTimeOffset startedAt;
    private Task? running;
    private CancellationTokenSource? cancellation;

    /// <summary>Whether a replay is running and how far it is.</summary>
    public AgentReplayStatusResponse Status
    {
        get
        {
            lock (gate)
            {
                return current is null
                    ? new AgentReplayStatusResponse(false, null, null, null, null, null, null)
                    : new AgentReplayStatusResponse(true, current.Id, current.Title, current.CustomerId, step, current.Transcript.Count, startedAt);
            }
        }
    }

    /// <summary>Starts the task in the background.</summary>
    /// <returns>False when another replay is still running.</returns>
    public bool TryStart(EvalTask task)
    {
        ArgumentNullException.ThrowIfNull(task);
        lock (gate)
        {
            if (current is not null)
            {
                return false;
            }

            current = task;
            step = 0;
            startedAt = clock.GetUtcNow();
            cancellation = new CancellationTokenSource();
            CancellationToken token = cancellation.Token;
            running = Task.Run(() => RunAsync(task, token), CancellationToken.None);
            return true;
        }
    }

    /// <summary>Cancels a running replay and waits until it has stopped; returns at once when none is running.</summary>
    public async Task CancelAndWaitAsync()
    {
        Task? toAwait;
        lock (gate)
        {
            cancellation?.Cancel();
            toAwait = running;
        }

        if (toAwait is not null)
        {
            await toAwait;
        }
    }

    private async Task RunAsync(EvalTask task, CancellationToken cancellationToken)
    {
        try
        {
            foreach (EvalStep recorded in task.Transcript)
            {
                if (options.ReplayStepDelayMs > 0)
                {
                    await Task.Delay(options.ReplayStepDelayMs, cancellationToken);
                }

                await RunStepAsync(task, recorded, cancellationToken);
                lock (gate)
                {
                    step++;
                }
            }
        }
        catch (OperationCanceledException)
        {
            logger.LogInformation("Replay of {TaskId} was cancelled", task.Id);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Replay of {TaskId} stopped on an error", task.Id);
        }
        finally
        {
            lock (gate)
            {
                current = null;
                running = null;
                cancellation?.Dispose();
                cancellation = null;
            }
        }
    }

    private async Task RunStepAsync(EvalTask task, EvalStep recorded, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = scopes.CreateAsyncScope();
        ClaimsPrincipal principal = await AgentPrincipals.ForCustomerAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), task.CustomerId, cancellationToken)
            ?? throw new InvalidOperationException($"Customer '{task.CustomerId}' has no buyer to act as.");
        AgentWire.TryParseTool(recorded.Tool, out AgentTool tool);
        AgentCallResult result = await scope.ServiceProvider.GetRequiredService<AgentToolInvoker>()
            .InvokeAsync(new AgentCaller(principal, AgentChannel.Replay, task.Id), tool, recorded.Arguments, cancellationToken);
        if (result.Outcome.ToWire() != recorded.Expect)
        {
            logger.LogWarning("Replay of {TaskId}: {Tool} was expected to be {Expected} but was {Outcome}", task.Id, recorded.Tool, recorded.Expect, result.Outcome.ToWire());
        }
    }
}
