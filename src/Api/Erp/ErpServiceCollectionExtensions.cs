using Polly;
using Microsoft.Extensions.Http.Resilience;

namespace DealerQuoteToOrder.Api.Erp;

/// <summary>Dependency-injection registration for the ERP client.</summary>
public static class ErpServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IErpClient"/> over a typed client with a demo-sized resilience pipeline
    /// (3 s per attempt, 10 s in total, two retries) and the singleton token provider.
    /// </summary>
    public static IServiceCollection AddErpClient(this IServiceCollection services, ErpOptions options)
    {
        services.AddSingleton(options);
        services.AddSingleton<ErpTokenProvider>();
        services.AddHttpClient(ErpTokenProvider.ClientName, client =>
        {
            client.BaseAddress = options.BaseAddress;
            client.Timeout = TimeSpan.FromSeconds(5);
        });
        services.AddHttpClient<IErpClient, MiErpClient>(client => client.BaseAddress = options.BaseAddress)
            .AddStandardResilienceHandler(resilience =>
            {
                resilience.AttemptTimeout.Timeout = TimeSpan.FromSeconds(3);
                resilience.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(10);
                resilience.Retry.MaxRetryAttempts = 2;
                resilience.Retry.Delay = TimeSpan.FromMilliseconds(300);
                resilience.Retry.ShouldHandle = args => ValueTask.FromResult(
                    HttpClientResiliencePredicates.IsTransient(args.Outcome) && !IsWrite(args.Context.GetRequestMessage()));
                resilience.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(30);
            });
        return services;
    }

    private static readonly string[] WritePaths = ["/OIS100MI/AddBatchHead", "/OIS100MI/AddBatchLine", "/OIS100MI/Confirm"];

    private static bool IsWrite(HttpRequestMessage? request) =>
        request?.RequestUri?.AbsolutePath is { } path && WritePaths.Any(write => path.Contains(write, StringComparison.OrdinalIgnoreCase));
}
