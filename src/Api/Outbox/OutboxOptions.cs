using System.Globalization;

namespace DealerQuoteToOrder.Api.Outbox;

/// <summary>Timing and limits of the background dispatcher, read from the <c>Outbox</c> configuration section.</summary>
public sealed class OutboxOptions
{
    private const double JitterShare = 0.2;

    /// <summary>False stops the background dispatcher from starting; the certification run turns it off.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>How long the dispatcher sleeps when nothing woke it.</summary>
    public required TimeSpan PollInterval { get; init; }

    /// <summary>Failed attempts after which a row is dead-lettered.</summary>
    public required int MaxAttempts { get; init; }

    /// <summary>Delay after the first failed attempt; it doubles with each further one.</summary>
    public required TimeSpan BaseDelay { get; init; }

    /// <summary>The longest delay between two attempts.</summary>
    public required TimeSpan MaxDelay { get; init; }

    /// <summary>A row left <c>Dispatching</c> longer than this is treated as <c>Pending</c> again.</summary>
    public required TimeSpan StaleLock { get; init; }

    /// <summary>Reads the options; a missing, malformed or non-positive value takes its default.</summary>
    public static OutboxOptions From(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return new OutboxOptions
        {
            Enabled = !string.Equals(configuration["Outbox:Enabled"], "false", StringComparison.OrdinalIgnoreCase),
            PollInterval = TimeSpan.FromMilliseconds(Read(configuration, "Outbox:PollIntervalMs", 500)),
            MaxAttempts = Read(configuration, "Outbox:MaxAttempts", 5),
            BaseDelay = TimeSpan.FromMilliseconds(Read(configuration, "Outbox:BaseDelayMs", 2000)),
            MaxDelay = TimeSpan.FromMilliseconds(Read(configuration, "Outbox:MaxDelayMs", 30_000)),
            StaleLock = TimeSpan.FromSeconds(Read(configuration, "Outbox:StaleLockSeconds", 60)),
        };
    }

    /// <summary>
    /// The delay before the next attempt after <paramref name="failedAttempts"/> failures: the base delay doubled per
    /// failure, capped at <see cref="MaxDelay"/>, then moved by up to plus or minus 20 percent.
    /// </summary>
    /// <param name="failedAttempts">Number of failed attempts so far, at least 1.</param>
    /// <param name="jitter">A number from 0 to 1 that picks the position inside the jitter band; 0.5 means no jitter.</param>
    public TimeSpan DelayFor(int failedAttempts, double jitter)
    {
        double doubled = BaseDelay.TotalMilliseconds * Math.Pow(2, Math.Max(0, failedAttempts - 1));
        double capped = Math.Min(doubled, MaxDelay.TotalMilliseconds);
        double factor = 1 + (((jitter * 2) - 1) * JitterShare);
        return TimeSpan.FromMilliseconds(capped * factor);
    }

    private static int Read(IConfiguration configuration, string key, int fallback) =>
        int.TryParse(configuration[key], NumberStyles.None, CultureInfo.InvariantCulture, out int value) && value > 0 ? value : fallback;
}
