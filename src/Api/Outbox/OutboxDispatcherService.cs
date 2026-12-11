using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Outbox;

/// <summary>
/// The background worker that drains the outbox: it waits for a wake-up or the poll interval, then takes due rows one at a
/// time, oldest first, and runs <see cref="OutboxDispatcher"/> for each in a fresh scope. A row is due when it is
/// <c>Pending</c> and its next attempt time has come, or when it has been <c>Dispatching</c> for longer than the stale lock.
/// </summary>
public sealed class OutboxDispatcherService(
    IServiceScopeFactory scopes,
    OutboxControl control,
    OutboxOptions options,
    TimeProvider clock,
    ILogger<OutboxDispatcherService> logger) : BackgroundService
{
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                while (!control.Paused && await DispatchNextAsync(stoppingToken))
                {
                }

                await control.WaitAsync(options.PollInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception) when (exception is DbUpdateException or InvalidOperationException)
            {
                logger.LogError(exception, "The outbox dispatcher hit an error and will try again");
                await Task.Delay(options.PollInterval, stoppingToken);
            }
        }
    }

    private async Task<bool> DispatchNextAsync(CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = scopes.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        DateTimeOffset now = clock.GetUtcNow();
        List<OutboxMessageEntity> open = await db.Outbox.AsNoTracking()
            .Where(row => row.Status == OutboxStatus.Pending || row.Status == OutboxStatus.Dispatching)
            .OrderBy(row => row.Id)
            .ToListAsync(cancellationToken);
        OutboxMessageEntity? due = open.FirstOrDefault(row => IsDue(row, now));
        if (due is null)
        {
            return false;
        }

        await scope.ServiceProvider.GetRequiredService<OutboxDispatcher>().DispatchAsync(due.Id, cancellationToken);
        return true;
    }

    private bool IsDue(OutboxMessageEntity row, DateTimeOffset now) =>
        row.Status == OutboxStatus.Pending
            ? row.NextAttemptAt is null || row.NextAttemptAt <= now
            : row.LastAttemptAt is null || now - row.LastAttemptAt >= options.StaleLock;
}
