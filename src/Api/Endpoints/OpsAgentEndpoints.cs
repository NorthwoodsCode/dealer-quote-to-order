using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Security;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Endpoints;

/// <summary>Ops routes for the agent lane under <c>/api/v1/ops/agent</c>.</summary>
public static class OpsAgentEndpoints
{
    /// <summary>Maps the agent ops routes onto the ops group, which already requires the ops role.</summary>
    public static RouteGroupBuilder MapOpsAgent(this RouteGroupBuilder ops)
    {
        RouteGroupBuilder group = ops.MapGroup("/agent");
        group.MapGet("/tokens", ListTokensAsync).WithName("listDealerTokens");
        return ops;
    }

    private static async Task<Ok<List<DealerTokenResponse>>> ListTokensAsync(AppDbContext db, DealerTokens tokens, CancellationToken cancellationToken)
    {
        List<(string Id, string Name)> customers = [.. (await db.Customers.AsNoTracking().OrderBy(customer => customer.Id).Select(customer => new { customer.Id, customer.Name }).ToListAsync(cancellationToken))
            .Select(customer => (customer.Id, customer.Name))];
        return TypedResults.Ok(customers.Select(customer => new DealerTokenResponse(customer.Id, customer.Name, tokens.For(customer.Id))).ToList());
    }
}
