namespace DealerQuoteToOrder.MockErp.Chaos;

/// <summary>Thread-safe holder of the current <see cref="ChaosSettings"/>.</summary>
public sealed class ChaosState
{
    private readonly Lock gate = new();
    private ChaosSettings current = ChaosSettings.None;

    /// <summary>The settings in force right now.</summary>
    public ChaosSettings Current
    {
        get
        {
            lock (gate)
            {
                return current;
            }
        }
    }

    /// <summary>Applies the given members and returns the settings after the change.</summary>
    public ChaosSettings Apply(ChaosUpdate update)
    {
        ArgumentNullException.ThrowIfNull(update);
        lock (gate)
        {
            current = new ChaosSettings(
                update.LatencyMs ?? current.LatencyMs,
                update.ErrorRate ?? current.ErrorRate,
                update.Down ?? current.Down,
                update.TimeoutAfterCommit ?? current.TimeoutAfterCommit);
            return current;
        }
    }

    /// <summary>Clears the one-shot flag and reports whether it was set.</summary>
    public bool TryConsumeTimeoutAfterCommit()
    {
        lock (gate)
        {
            if (!current.TimeoutAfterCommit)
            {
                return false;
            }

            current = current with { TimeoutAfterCommit = false };
            return true;
        }
    }

    /// <summary>Removes every fault.</summary>
    public void Reset()
    {
        lock (gate)
        {
            current = ChaosSettings.None;
        }
    }
}
