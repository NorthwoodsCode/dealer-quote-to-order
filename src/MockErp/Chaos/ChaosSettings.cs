namespace DealerQuoteToOrder.MockErp.Chaos;

/// <summary>The fault injection currently in force.</summary>
/// <param name="LatencyMs">Delay added to every call.</param>
/// <param name="ErrorRate">Share of execute calls answered with HTTP 500.</param>
/// <param name="Down">When true every call except the control routes answers HTTP 503.</param>
/// <param name="TimeoutAfterCommit">One shot: the next Confirm creates the order and then answers HTTP 504.</param>
public sealed record ChaosSettings(int LatencyMs, double ErrorRate, bool Down, bool TimeoutAfterCommit)
{
    /// <summary>The largest latency the mock accepts, in milliseconds.</summary>
    public const int MaxLatencyMs = 60_000;

    /// <summary>No faults at all.</summary>
    public static ChaosSettings None { get; } = new(0, 0d, false, false);
}

/// <summary>A partial change to <see cref="ChaosSettings"/>; omitted members keep their value.</summary>
/// <param name="LatencyMs">New latency, from 0 to 60000.</param>
/// <param name="ErrorRate">New error rate, from 0 to 1.</param>
/// <param name="Down">New down flag.</param>
/// <param name="TimeoutAfterCommit">New one-shot flag.</param>
public sealed record ChaosUpdate(int? LatencyMs, double? ErrorRate, bool? Down, bool? TimeoutAfterCommit)
{
    /// <summary>Returns the reason a value is out of range, or null when every given value is valid.</summary>
    public string? Validate()
    {
        if (LatencyMs is < 0 or > ChaosSettings.MaxLatencyMs)
        {
            return $"latencyMs must be from 0 to {ChaosSettings.MaxLatencyMs}.";
        }

        if (ErrorRate is { } rate && !(rate >= 0d && rate <= 1d))
        {
            return "errorRate must be from 0 to 1.";
        }

        return null;
    }
}
