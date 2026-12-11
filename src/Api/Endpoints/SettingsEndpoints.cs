using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Endpoints;

/// <summary><c>GET /api/v1/settings</c>.</summary>
public static class SettingsEndpoints
{
    /// <summary>Maps the settings route.</summary>
    public static IEndpointRouteBuilder MapSettings(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/v1/settings", GetAsync).WithName("getSettings").AllowAnonymous();
        return routes;
    }

    private static async Task<Ok<SettingsResponse>> GetAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        StorefrontSettingsEntity settings = await db.Settings.AsNoTracking().SingleAsync(s => s.Id == StorefrontSettingsEntity.SingletonId, cancellationToken);
        return TypedResults.Ok(new SettingsResponse(
            settings.RealTimePricing,
            settings.RealTimeInventory,
            settings.StorefrontAccess,
            settings.EnableWebMcpTools,
            settings.Brand,
            settings.DemoBadge));
    }
}
