using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Security;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DealerQuoteToOrder.Api.Endpoints;

/// <summary>Ops console routes under <c>/api/v1/ops</c>.</summary>
public static class OpsEndpoints
{
    /// <summary>Maps the ops routes; all require the ops role.</summary>
    public static IEndpointRouteBuilder MapOps(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapGroup("/api/v1/ops").RequireAuthorization(Policies.Ops);
        group.MapPost("/reset", ResetAsync).WithName("resetDemo");
        return routes;
    }

    private static async Task<Ok<ResetResult>> ResetAsync(DatabaseSeeder seeder, CancellationToken cancellationToken)
    {
        ResetOutcome outcome = await seeder.ResetAsync(cancellationToken);
        return TypedResults.Ok(new ResetResult(outcome.ResetAt, outcome.DurationMs, outcome.Counts));
    }
}
