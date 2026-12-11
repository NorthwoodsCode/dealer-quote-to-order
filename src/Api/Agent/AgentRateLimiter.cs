namespace DealerQuoteToOrder.Api.Agent;

/// <summary>
/// An in-memory sliding window of tool calls per caller. The caller is the customer plus the buyer, so two buyers of one customer
/// have their own allowance. A reset forgets every window.
/// </summary>
public sealed class AgentRateLimiter(AgentOptions options, TimeProvider clock)
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    private readonly Lock gate = new();
    private readonly Dictionary<string, Queue<DateTimeOffset>> calls = new(StringComparer.Ordinal);

    /// <summary>Counts one call for the caller when the window has room.</summary>
    /// <param name="key">The caller: customer id and user email.</param>
    /// <param name="retryAfter">When the call is refused, how long until the oldest call leaves the window.</param>
    /// <returns>True when the call may proceed.</returns>
    public bool TryAcquire(string key, out TimeSpan retryAfter)
    {
        DateTimeOffset now = clock.GetUtcNow();
        lock (gate)
        {
            if (!calls.TryGetValue(key, out Queue<DateTimeOffset>? window))
            {
                window = new Queue<DateTimeOffset>();
                calls[key] = window;
            }

            while (window.Count > 0 && now - window.Peek() >= Window)
            {
                window.Dequeue();
            }

            if (window.Count >= options.RateLimitPerMinute)
            {
                retryAfter = window.Peek() + Window - now;
                return false;
            }

            window.Enqueue(now);
            retryAfter = TimeSpan.Zero;
            return true;
        }
    }

    /// <summary>Forgets every caller's window.</summary>
    public void Reset()
    {
        lock (gate)
        {
            calls.Clear();
        }
    }
}
