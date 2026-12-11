using System.Security.Claims;
using DealerQuoteToOrder.Api.Catalog;
using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Http;
using DealerQuoteToOrder.Api.Pricing;
using DealerQuoteToOrder.Api.Security;
using DealerQuoteToOrder.Domain.Catalog;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Endpoints;

/// <summary>ERP-backed pricing and inventory: <c>/api/v1/realtimepricing</c> and <c>/api/v1/realtimeinventory</c>.</summary>
public static class PricingEndpoints
{
    /// <summary>Most lines or products one pricing or inventory request may carry.</summary>
    internal const int MaxLines = 50;

    /// <summary>Largest quantity one pricing line may ask for.</summary>
    internal const int MaxQuantity = 9999;

    /// <summary>Maps both routes; pricing needs a signed-in buyer, inventory is anonymous.</summary>
    public static IEndpointRouteBuilder MapPricing(this IEndpointRouteBuilder routes)
    {
        routes.MapPost("/api/v1/realtimepricing", PriceAsync).WithName("getRealTimePricing").RequireAuthorization();
        routes.MapPost("/api/v1/realtimeinventory", InventoryAsync).WithName("getRealTimeInventory").AllowAnonymous();
        return routes;
    }

    private static async Task<Results<Ok<PricingResponse>, ValidationProblem, ProblemHttpResult>> PriceAsync(
        PricingRequest request,
        ClaimsPrincipal principal,
        ProductCatalog catalog,
        PriceService prices,
        CancellationToken cancellationToken)
    {
        if (!CustomerScope.TryGet(principal, out string customerId))
        {
            return ProblemResults.Forbidden("Pricing is scoped to a dealer customer; this user has none.");
        }

        List<PricingLineRequest> lines = request.Lines ?? [];
        if (lines.Count is < 1 or > MaxLines)
        {
            return ProblemResults.Invalid("lines", $"lines must hold from 1 to {MaxLines} entries.");
        }

        IReadOnlyDictionary<string, Product> products = await catalog.FindManyAsync(lines.Select(line => line.ProductId ?? string.Empty), cancellationToken);
        Dictionary<string, string[]> errors = Validate(lines, products);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        List<PriceResultResponse> results = [];
        for (int index = 0; index < lines.Count; index++)
        {
            PricingLineRequest line = lines[index];
            PriceOutcome? outcome = await prices.TryGetAsync(customerId, null, line.ProductId!, line.Uom!, line.Qty, cancellationToken);
            if (outcome is null)
            {
                if (prices.RejectionFor(line.ProductId!) is { } rejection)
                {
                    return ProblemResults.Invalid($"lines[{index}].productId", $"{rejection.Code}: {rejection.Message}");
                }

                return ProblemResults.ErpUnavailable($"The ERP did not answer and no cached price exists for {line.ProductId} ({line.Uom} x {line.Qty}).");
            }

            results.Add(new PriceResultResponse(
                line.ProductId!,
                line.Uom!,
                line.Qty,
                outcome.UnitPrice,
                outcome.ExtendedPrice,
                outcome.ListPrice,
                outcome.Currency,
                outcome.Source,
                outcome.AsOf,
                [.. outcome.Breaks.Select(priceBreak => new PriceBreakResponse(priceBreak.MinQty, priceBreak.UnitPrice))]));
        }

        return TypedResults.Ok(new PricingResponse(results));
    }

    private static async Task<Results<Ok<InventoryResponse>, ValidationProblem, ProblemHttpResult>> InventoryAsync(
        InventoryRequest request,
        AppDbContext db,
        ProductCatalog catalog,
        InventoryService inventory,
        CancellationToken cancellationToken)
    {
        List<string?> ids = request.ProductIds ?? [];
        if (ids.Count is < 1 or > MaxLines)
        {
            return ProblemResults.Invalid("productIds", $"productIds must hold from 1 to {MaxLines} entries.");
        }

        IReadOnlyDictionary<string, Product> products = await catalog.FindManyAsync(ids.Select(id => id ?? string.Empty), cancellationToken);
        Dictionary<string, string[]> errors = [];
        for (int index = 0; index < ids.Count; index++)
        {
            if (string.IsNullOrWhiteSpace(ids[index]) || !products.ContainsKey(ids[index]!))
            {
                errors[$"productIds[{index}]"] = [$"Unknown product '{ids[index]}'."];
            }
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        Dictionary<string, string> names = await db.Warehouses.AsNoTracking().ToDictionaryAsync(warehouse => warehouse.Id, warehouse => warehouse.Name, cancellationToken);
        List<InventoryResultResponse> results = [];
        for (int index = 0; index < ids.Count; index++)
        {
            string id = ids[index]!;
            InventoryResultResponse? result = await inventory.TryGetAsync(id, names, cancellationToken);
            if (result is null)
            {
                if (inventory.RejectionFor(id) is { } rejection)
                {
                    return ProblemResults.Invalid($"productIds[{index}]", $"{rejection.Code}: {rejection.Message}");
                }

                return ProblemResults.ErpUnavailable($"The ERP did not answer and no cached availability exists for {id}.");
            }

            results.Add(result);
        }

        return TypedResults.Ok(new InventoryResponse(results));
    }

    /// <summary>Checks pricing lines against the catalog: known product, sold unit, quantity in range.</summary>
    internal static Dictionary<string, string[]> Validate(List<PricingLineRequest> lines, IReadOnlyDictionary<string, Product> products)
    {
        Dictionary<string, string[]> errors = [];
        for (int index = 0; index < lines.Count; index++)
        {
            PricingLineRequest line = lines[index];
            Product? product = null;
            if (string.IsNullOrWhiteSpace(line.ProductId) || !products.TryGetValue(line.ProductId, out product))
            {
                errors[$"lines[{index}].productId"] = [$"Unknown product '{line.ProductId}'."];
            }

            if (product is not null && (string.IsNullOrWhiteSpace(line.Uom) || !product.Sells(line.Uom)))
            {
                errors[$"lines[{index}].uom"] = [$"Product '{product.Id}' is not sold in unit '{line.Uom}'."];
            }

            if (line.Qty is < 1 or > MaxQuantity)
            {
                errors[$"lines[{index}].qty"] = [$"qty must be from 1 to {MaxQuantity}."];
            }
        }

        return errors;
    }
}
