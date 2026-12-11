using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Data;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DealerQuoteToOrder.Api.Endpoints;

/// <summary><c>GET /health</c>.</summary>
public static class HealthEndpoints
{
    /// <summary>Maps the health route.</summary>
    public static IEndpointRouteBuilder MapHealth(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/health", GetAsync).WithName("getHealth").AllowAnonymous();
        return routes;
    }

    private static async Task<Results<Ok<HealthResponse>, ProblemHttpResult>> GetAsync(
        AppDbContext db,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        if (!await db.Database.CanConnectAsync(cancellationToken))
        {
            return TypedResults.Problem(title: "Database unavailable", statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        return TypedResults.Ok(new HealthResponse("ok", "api", ApiAssembly.Version, "ok", clock.GetUtcNow()));
    }
}
