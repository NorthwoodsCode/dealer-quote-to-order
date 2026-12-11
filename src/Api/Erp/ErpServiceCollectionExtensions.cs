using Polly;
using Polly.CircuitBreaker;

namespace DealerQuoteToOrder.Api.Erp;

/// <summary>Dependency-injection registration for the ERP client.</summary>
public static class ErpServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IErpClient"/> over two named HTTP clients: <see cref="ErpClientNames.Read"/> with an 800 ms
    /// total budget, a jittered retry and a circuit breaker, and <see cref="ErpClientNames.Write"/> with a longer budget
    /// and no retry. Every client logs each attempt through <see cref="IntegrationLogHandler"/>.
    /// </summary>
    public static IServiceCollection AddErpClient(this IServiceCollection services, ErpOptions options)
    {
        CircuitBreakerManualControl breakerControl = new();
        services.AddSingleton(options);
        services.AddSingleton(breakerControl);
        services.AddSingleton<ErpTokenProvider>();
        services.AddSingleton<IntegrationLog>();
        services.AddTransient<IntegrationLogHandler>();
        services.AddTransient<IErpClient, MiErpClient>();

        services.AddHttpClient(ErpTokenProvider.ClientName, client =>
            {
                client.BaseAddress = options.BaseAddress;
                client.Timeout = TimeSpan.FromSeconds(5);
            })
            .AddHttpMessageHandler<IntegrationLogHandler>();

        IHttpClientBuilder read = services.AddHttpClient(ErpClientNames.Read, client => client.BaseAddress = options.BaseAddress);
        read.AddStandardResilienceHandler(resilience =>
        {
            resilience.TotalRequestTimeout.Timeout = TimeSpan.FromMilliseconds(800);
            resilience.AttemptTimeout.Timeout = TimeSpan.FromMilliseconds(350);
            resilience.Retry.MaxRetryAttempts = 2;
            resilience.Retry.BackoffType = DelayBackoffType.Exponential;
            resilience.Retry.Delay = TimeSpan.FromMilliseconds(50);
            resilience.Retry.UseJitter = true;
            resilience.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(10);
            resilience.CircuitBreaker.MinimumThroughput = 4;
            resilience.CircuitBreaker.FailureRatio = 0.5;
            resilience.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(5);
            resilience.CircuitBreaker.ManualControl = breakerControl;
        });
        read.AddHttpMessageHandler<IntegrationLogHandler>();

        IHttpClientBuilder write = services.AddHttpClient(ErpClientNames.Write, client => client.BaseAddress = options.BaseAddress);
        write.AddStandardResilienceHandler(resilience =>
        {
            resilience.AttemptTimeout.Timeout = TimeSpan.FromSeconds(3);
            resilience.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(10);
            resilience.Retry.ShouldHandle = static _ => ValueTask.FromResult(false);
        });
        write.AddHttpMessageHandler<IntegrationLogHandler>();
        return services;
    }
}
