using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;

namespace DealerQuoteToOrder.Api.Erp;

/// <summary>The outcome values of an integration log row.</summary>
public static class IntegrationOutcomes
{
    /// <summary>The ERP answered and the transaction succeeded.</summary>
    public const string Ok = "ok";

    /// <summary>The ERP answered with a business error inside its envelope.</summary>
    public const string Error = "error";

    /// <summary>An HTTP failure status or no connection.</summary>
    public const string Unavailable = "unavailable";

    /// <summary>The attempt was cancelled by the pipeline's timeout.</summary>
    public const string Timeout = "timeout";

    /// <summary>Every value, in the order the contract lists them.</summary>
    public static IReadOnlyList<string> All { get; } = [Ok, Error, Unavailable, Timeout];
}

/// <summary>
/// Writes integration log rows with their own short-lived <see cref="AppDbContext"/>, so a row survives whatever
/// happens to the caller's unit of work, and mirrors each row as one JSON console log line.
/// A failure to write a row is logged and swallowed: the log must never break the call it describes.
/// </summary>
public sealed class IntegrationLog(IServiceScopeFactory scopes, ILogger<IntegrationLog> logger)
{
    private readonly AsyncLocal<bool> suppressed = new();

    /// <summary>
    /// Stops rows from being stored (and logged) on the current logical call chain until the returned scope is disposed.
    /// The demo reset uses it for the calls that pre-warm the caches, whose rows it would delete again anyway.
    /// </summary>
    public IDisposable Suppress()
    {
        suppressed.Value = true;
        return new SuppressionScope(suppressed);
    }

    /// <summary>Stores the row and logs it, unless <see cref="Suppress"/> is in force.</summary>
    public async Task WriteAsync(IntegrationLogEntity entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (suppressed.Value)
        {
            return;
        }

        logger.LogInformation(
            "ERP call {Program}/{Transaction} {Outcome} in {DurationMs} ms: {Detail}",
            entry.Program,
            entry.Transaction,
            entry.Outcome,
            entry.DurationMs,
            entry.Detail ?? string.Empty);
        try
        {
            await using AsyncServiceScope scope = scopes.CreateAsyncScope();
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.IntegrationLog.Add(entry);
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception exception) when (exception is Microsoft.EntityFrameworkCore.DbUpdateException or InvalidOperationException)
        {
            logger.LogWarning(exception, "An integration log row for {Program}/{Transaction} could not be stored", entry.Program, entry.Transaction);
        }
    }

    private sealed class SuppressionScope(AsyncLocal<bool> flag) : IDisposable
    {
        public void Dispose() => flag.Value = false;
    }
}
