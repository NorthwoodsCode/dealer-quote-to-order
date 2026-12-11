namespace DealerQuoteToOrder.Api.Outbox;

/// <summary>
/// The demo switches of the Api itself. <see cref="NaiveRetry"/> is pre-fix mode: the dispatcher forgets what it recorded
/// and restarts from AddBatchHead on every retry, which reproduces the duplicate order of RCA-001.
/// </summary>
public sealed class DemoMode
{
    private readonly bool initialNaiveRetry;
    private volatile bool naiveRetry;

    /// <summary>Creates the switches with <see cref="NaiveRetry"/> at the given starting value.</summary>
    public DemoMode(bool initialNaiveRetry)
    {
        this.initialNaiveRetry = initialNaiveRetry;
        naiveRetry = initialNaiveRetry;
    }

    /// <summary>True while pre-fix mode is on.</summary>
    public bool NaiveRetry
    {
        get => naiveRetry;
        set => naiveRetry = value;
    }

    /// <summary>Reads the configured starting value from <c>Demo:NaiveRetry</c>.</summary>
    public static DemoMode From(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return new DemoMode(bool.TryParse(configuration["Demo:NaiveRetry"], out bool configured) && configured);
    }

    /// <summary>Returns the switch to its configured starting value; the demo reset calls this.</summary>
    public void Reset() => naiveRetry = initialNaiveRetry;
}
