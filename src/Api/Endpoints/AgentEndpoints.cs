using System.Security.Claims;
using DealerQuoteToOrder.Api.Agent;
using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Endpoints;

/// <summary>
/// The agent tool routes under <c>/api/v1/agent</c>. Each tool route is a thin shell over <see cref="AgentToolService"/>, which holds
/// the gates and the audit; the status route is not a tool and answers whatever the kill switch says.
/// </summary>
public static class AgentEndpoints
{
    private const string ChannelHeader = "X-Agent-Channel";

    /// <summary>Maps the tool routes and the status route; every route needs a signed-in principal.</summary>
    public static IEndpointRouteBuilder MapAgent(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapGroup("/api/v1/agent").RequireAuthorization();
        group.MapGet("/context", (HttpContext http, ClaimsPrincipal user, AgentToolService tools, CancellationToken ct) =>
            Respond(tools.GetSessionContextAsync(Caller(http, user), ct))).WithName("getAgentContext");
        group.MapGet("/products", (string? q, int? limit, HttpContext http, ClaimsPrincipal user, AgentToolService tools, CancellationToken ct) =>
            Respond(tools.SearchProductsAsync(Caller(http, user), q, limit, ct))).WithName("searchAgentProducts");
        group.MapPost("/prices", (PricingRequest request, HttpContext http, ClaimsPrincipal user, AgentToolService tools, CancellationToken ct) =>
            Respond(tools.GetPriceAndAvailabilityAsync(Caller(http, user), request, ct))).WithName("getAgentPriceAndAvailability");
        group.MapGet("/cart", (HttpContext http, ClaimsPrincipal user, AgentToolService tools, CancellationToken ct) =>
            Respond(tools.GetCartAsync(Caller(http, user), ct))).WithName("getAgentCart");
        group.MapPut("/cart/lines", (SetCartLinesRequest request, HttpContext http, ClaimsPrincipal user, AgentToolService tools, CancellationToken ct) =>
            Respond(tools.SetCartLinesAsync(Caller(http, user), request, ct))).WithName("setAgentCartLines");
        group.MapGet("/orders", (int? limit, HttpContext http, ClaimsPrincipal user, AgentToolService tools, CancellationToken ct) =>
            Respond(tools.ListRecentOrdersAsync(Caller(http, user), limit, ct))).WithName("listAgentOrders");
        group.MapGet("/orders/{webOrderNumber}", (string webOrderNumber, HttpContext http, ClaimsPrincipal user, AgentToolService tools, CancellationToken ct) =>
            Respond(tools.GetOrderStatusAsync(Caller(http, user), webOrderNumber, ct))).WithName("getAgentOrder");
        group.MapGet("/status", StatusAsync).WithName("getAgentStatus");
        return routes;
    }

    private static async Task<IResult> Respond(Task<AgentCallResult> call) => (await call).ToHttpResult();

    private static AgentCaller Caller(HttpContext http, ClaimsPrincipal user)
    {
        string? header = http.Request.Headers[ChannelHeader].FirstOrDefault();
        AgentChannel channel = AgentWire.TryParseChannel(header, out AgentChannel parsed) && parsed != AgentChannel.Replay ? parsed : AgentChannel.Api;
        return new AgentCaller(user, channel);
    }

    private static async Task<Ok<AgentStatusResponse>> StatusAsync(AppDbContext db, AgentReplayRunner replay, CancellationToken cancellationToken)
    {
        StorefrontSettingsEntity settings = await db.Settings.AsNoTracking().SingleAsync(candidate => candidate.Id == StorefrontSettingsEntity.SingletonId, cancellationToken);
        return TypedResults.Ok(new AgentStatusResponse(settings.AgentToolsEnabled, settings.EnableWebMcpTools, replay.Status));
    }
}
