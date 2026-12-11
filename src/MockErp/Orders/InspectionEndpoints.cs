using DealerQuoteToOrder.MockErp.Auth;

namespace DealerQuoteToOrder.MockErp.Orders;

/// <summary>Counts after a reset.</summary>
/// <param name="Batches">Batches held; zero after a reset.</param>
/// <param name="Orders">Orders held; zero after a reset.</param>
public sealed record ResetCounts(int Batches, int Orders);

/// <summary><c>GET /_orders</c> and <c>POST /_reset</c>: inspection and reset for tests and the ops console.</summary>
public static class InspectionEndpoints
{
    /// <summary>Maps both routes behind the bearer filter.</summary>
    public static IEndpointRouteBuilder MapInspection(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/_orders", (ErpStore store) => TypedResults.Ok(store.Snapshot()))
            .RequireBearer()
            .WithName("listOrders");
        routes.MapPost("/_reset", (ErpStore store) =>
            {
                store.Reset();
                return TypedResults.Ok(new ResetCounts(0, 0));
            })
            .RequireBearer()
            .WithName("reset");
        return routes;
    }
}
