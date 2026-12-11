namespace DealerQuoteToOrder.MockErp.Chaos;

/// <summary>
/// Applies latency, the down switch and the random error rate before the endpoint runs.
/// The health, chaos and reset routes are never delayed or refused, so an operator can always clear the faults;
/// inspection and ship events go through the faults like any other call to a down ERP.
/// </summary>
public sealed class ChaosMiddleware(RequestDelegate next, ChaosState chaos, TimeProvider clock)
{
    private const string ExecuteRoot = "/M3";

    private static readonly string[] ControlPaths = ["/health", "/_chaos", "/_reset"];

    /// <summary>Runs the faults, then the rest of the pipeline unless a fault answered.</summary>
    public async Task InvokeAsync(HttpContext context)
    {
        PathString path = context.Request.Path;
        if (ControlPaths.Any(control => path.Equals(control, StringComparison.OrdinalIgnoreCase)))
        {
            await next(context);
            return;
        }

        ChaosSettings settings = chaos.Current;
        if (settings.LatencyMs > 0)
        {
            try
            {
                await Task.Delay(TimeSpan.FromMilliseconds(settings.LatencyMs), clock, context.RequestAborted);
            }
            catch (OperationCanceledException)
            {
                context.Abort();
                return;
            }
        }

        if (settings.Down)
        {
            await Fail(context, StatusCodes.Status503ServiceUnavailable, "Service unavailable", "The mock is switched down by its chaos settings.");
            return;
        }

        if (settings.ErrorRate > 0d && path.StartsWithSegments(ExecuteRoot, StringComparison.Ordinal) && Random.Shared.NextDouble() < settings.ErrorRate)
        {
            await Fail(context, StatusCodes.Status500InternalServerError, "Injected error", "The mock answered this call with an injected HTTP 500.");
            return;
        }

        await next(context);
    }

    private static Task Fail(HttpContext context, int status, string title, string detail) =>
        Results.Problem(statusCode: status, title: title, detail: detail).ExecuteAsync(context);
}
