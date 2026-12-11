namespace DealerQuoteToOrder.Api.Outbox;

/// <summary>What endpoints and tests may do to the background dispatcher.</summary>
public interface IOutboxControl
{
    /// <summary>When true the dispatcher claims no new row; a dispatch already running finishes.</summary>
    public bool Paused { get; set; }

    /// <summary>Tells the dispatcher that a row may be due, so it does not wait out its poll interval.</summary>
    public void Wake();
}

/// <summary>Singleton behind <see cref="IOutboxControl"/> that also lets the dispatcher sleep until woken.</summary>
public sealed class OutboxControl : IOutboxControl
{
    private readonly SemaphoreSlim signal = new(0, 1);
    private volatile bool paused;

    /// <inheritdoc />
    public bool Paused
    {
        get => paused;
        set => paused = value;
    }

    /// <inheritdoc />
    public void Wake()
    {
        try
        {
            signal.Release();
        }
        catch (SemaphoreFullException)
        {
            // A wake-up is already waiting; one is enough.
        }
    }

    /// <summary>Waits until <see cref="Wake"/> is called or the timeout passes.</summary>
    public async Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken) =>
        await signal.WaitAsync(timeout, cancellationToken);
}
