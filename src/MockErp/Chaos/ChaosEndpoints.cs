using DealerQuoteToOrder.MockErp.Auth;

namespace DealerQuoteToOrder.MockErp.Chaos;

/// <summary><c>GET /_chaos</c> and <c>POST /_chaos</c>: read and change the fault injection.</summary>
public static class ChaosEndpoints
{
    /// <summary>Maps both routes behind the bearer filter.</summary>
    public static IEndpointRouteBuilder MapChaos(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/_chaos", (ChaosState chaos) => Results.Ok(chaos.Current))
            .RequireBearer()
            .WithName("getChaos");
        routes.MapPost("/_chaos", (ChaosUpdate? update, ChaosState chaos) =>
            {
                if (update is null)
                {
                    return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid chaos settings", detail: "A JSON body is required.");
                }

                return update.Validate() is { } problem
                    ? Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid chaos settings", detail: problem)
                    : Results.Ok(chaos.Apply(update));
            })
            .RequireBearer()
            .WithName("setChaos");
        return routes;
    }
}
