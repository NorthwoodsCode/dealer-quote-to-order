using System.Security.Claims;
using DealerQuoteToOrder.Api.Carts;
using DealerQuoteToOrder.Api.Catalog;
using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Api.Http;
using DealerQuoteToOrder.Api.Security;
using DealerQuoteToOrder.Domain.Carts;
using DealerQuoteToOrder.Domain.Catalog;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DealerQuoteToOrder.Api.Endpoints;

/// <summary>Cart routes under <c>/api/v1/carts/current</c>; every route needs a signed-in buyer.</summary>
public static class CartEndpoints
{
    private const int MaxQuantity = 9999;

    /// <summary>Maps the cart routes.</summary>
    public static IEndpointRouteBuilder MapCarts(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapGroup("/api/v1/carts/current").RequireAuthorization();
        group.MapGet("/", GetAsync).WithName("getCurrentCart");
        group.MapPost("/cartlines", AddAsync).WithName("addCartLine");
        group.MapPatch("/cartlines/{id}", UpdateAsync).WithName("updateCartLine");
        group.MapDelete("/cartlines/{id}", RemoveAsync).WithName("removeCartLine");
        return routes;
    }

    private static async Task<Results<Ok<CartResponse>, ProblemHttpResult>> GetAsync(
        ClaimsPrincipal principal,
        CartRepository carts,
        CartPresenter presenter,
        CancellationToken cancellationToken)
    {
        if (!CustomerScope.TryGet(principal, out string customerId))
        {
            return NoCustomer();
        }

        CartEntity entity = await carts.GetOrCreateAsync(customerId, cancellationToken);
        return TypedResults.Ok(await presenter.PresentAsync(CartRepository.ToDomain(entity), entity.UpdatedAt, entity.AgentPreparedAt, cancellationToken));
    }

    private static async Task<Results<Created<CartLineResponse>, ValidationProblem, ProblemHttpResult>> AddAsync(
        AddCartLineRequest request,
        ClaimsPrincipal principal,
        ProductCatalog catalog,
        CartRepository carts,
        CartPresenter presenter,
        CancellationToken cancellationToken)
    {
        if (!CustomerScope.TryGet(principal, out string customerId))
        {
            return NoCustomer();
        }

        if (string.IsNullOrWhiteSpace(request.ProductId))
        {
            return ProblemResults.Invalid("productId", "productId is required.");
        }

        Product? product = await catalog.FindAsync(request.ProductId, cancellationToken);
        if (product is null)
        {
            return ProblemResults.NotFound($"No product '{request.ProductId}'.");
        }

        Dictionary<string, string[]> errors = [];
        if (string.IsNullOrWhiteSpace(request.Uom) || !product.Sells(request.Uom))
        {
            errors["uom"] = [$"Product '{product.Id}' is not sold in unit '{request.Uom}'."];
        }

        if (request.Qty is < 1 or > MaxQuantity)
        {
            errors["qty"] = [$"qty must be from 1 to {MaxQuantity}."];
        }

        ConfigurationCheck check = LineConfigurations.Check(product, request.Configuration?.Model, request.Configuration?.Selections);
        if (!check.IsValid)
        {
            errors["configuration"] = [.. check.Errors];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        CartEntity entity = await carts.GetOrCreateAsync(customerId, cancellationToken);
        CartLine added = new(Guid.NewGuid(), product.Id, request.Uom!, request.Qty, check.Configuration);
        Cart cart = CartRepository.ToDomain(entity).Add(added);
        if (cart.Lines.Any(line => line.Qty > MaxQuantity))
        {
            return ProblemResults.Invalid("qty", $"Quantity in the cart cannot exceed {MaxQuantity} for one product and unit.");
        }

        await carts.SaveAsync(entity, cart, cancellationToken);

        CartLine stored = check.Configuration is null
            ? cart.Lines.First(line => line.Configuration is null && line.ProductId == added.ProductId && line.Uom == added.Uom)
            : added;
        CartLineResponse response = await presenter.PresentLineAsync(customerId, entity.ShipToId, stored, cancellationToken);
        return TypedResults.Created($"/api/v1/carts/current/cartlines/{stored.Id}", response);
    }

    private static async Task<Results<Ok<CartLineResponse>, ValidationProblem, ProblemHttpResult>> UpdateAsync(
        Guid id,
        UpdateCartLineRequest request,
        ClaimsPrincipal principal,
        CartRepository carts,
        CartPresenter presenter,
        CancellationToken cancellationToken)
    {
        if (!CustomerScope.TryGet(principal, out string customerId))
        {
            return NoCustomer();
        }

        if (request.Qty is < 1 or > MaxQuantity)
        {
            return ProblemResults.Invalid("qty", $"qty must be from 1 to {MaxQuantity}.");
        }

        CartEntity entity = await carts.GetOrCreateAsync(customerId, cancellationToken);
        Cart cart = CartRepository.ToDomain(entity);
        if (cart.Lines.All(line => line.Id != id))
        {
            return ProblemResults.NotFound($"No cart line '{id}'.");
        }

        cart = cart.ChangeQty(id, request.Qty);
        await carts.SaveAsync(entity, cart, cancellationToken);
        return TypedResults.Ok(await presenter.PresentLineAsync(customerId, entity.ShipToId, cart.Lines.Single(line => line.Id == id), cancellationToken));
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> RemoveAsync(
        Guid id,
        ClaimsPrincipal principal,
        CartRepository carts,
        CancellationToken cancellationToken)
    {
        if (!CustomerScope.TryGet(principal, out string customerId))
        {
            return NoCustomer();
        }

        CartEntity entity = await carts.GetOrCreateAsync(customerId, cancellationToken);
        Cart cart = CartRepository.ToDomain(entity);
        if (cart.Lines.All(line => line.Id != id))
        {
            return ProblemResults.NotFound($"No cart line '{id}'.");
        }

        await carts.SaveAsync(entity, cart.Remove(id), cancellationToken);
        return TypedResults.NoContent();
    }

    private static ProblemHttpResult NoCustomer() =>
        ProblemResults.Forbidden("Carts belong to a dealer customer; this user has none.");
}
