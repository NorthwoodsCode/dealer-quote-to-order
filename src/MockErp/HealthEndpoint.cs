namespace DealerQuoteToOrder.MockErp;

/// <summary><c>GET /health</c>.</summary>
public static class HealthEndpoint
{
    /// <summary>Maps the health route.</summary>
    public static IEndpointRouteBuilder MapHealth(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/health", (TimeProvider clock) => TypedResults.Ok(new HealthResponse("ok", "mockerp", MockErpAssembly.Version, clock.GetUtcNow())))
            .WithName("getHealth");
        return routes;
    }
}

/// <summary>Health document of the MockErp contract.</summary>
/// <param name="Status">Always <c>ok</c>.</param>
/// <param name="Service">Always <c>mockerp</c>.</param>
/// <param name="Version">Informational assembly version.</param>
/// <param name="Time">Server time.</param>
public sealed record HealthResponse(string Status, string Service, string Version, DateTimeOffset Time);
