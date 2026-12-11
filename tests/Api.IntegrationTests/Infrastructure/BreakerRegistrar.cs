using Microsoft.Extensions.Hosting;
using Polly.CircuitBreaker;

namespace DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

/// <summary>
/// Hands the circuit breaker control of each host built from an <see cref="ApiFactory"/> to the factory, so a test can close
/// the breaker of every host, including the ones made with <see cref="ApiFactory.WithSettings"/>.
/// </summary>
public sealed class BreakerRegistrar(CircuitBreakerManualControl control, ApiFactory factory) : IHostedService
{
    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        factory.RegisterBreaker(control);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
    {
        factory.UnregisterBreaker(control);
        return Task.CompletedTask;
    }
}
