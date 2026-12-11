using DealerQuoteToOrder.Api.Catalog;
using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Pricing;
using DealerQuoteToOrder.Domain.Carts;
using DealerQuoteToOrder.Domain.Catalog;

namespace DealerQuoteToOrder.Api.Carts;

/// <summary>Prices cart lines through the ERP (live, else cached) and shapes the cart documents.</summary>
public sealed class CartPresenter(ProductCatalog catalog, PriceService prices)
{
    private const string Currency = "USD";

    /// <summary>Prices every line and builds the cart document; unpriced lines simply carry no price.</summary>
    public async Task<CartResponse> PresentAsync(Cart cart, DateTimeOffset updatedAt, DateTimeOffset? agentPreparedAt, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<string, Product> products = await catalog.FindManyAsync(cart.Lines.Select(line => line.ProductId), cancellationToken);
        List<CartLineResponse> lines = [];
        List<DateTimeOffset> asOf = [];
        foreach (CartLine line in cart.Lines)
        {
            (CartLineResponse response, DateTimeOffset? priceTime) = await PriceLineAsync(cart.CustomerId, cart.ShipToId, line, products[line.ProductId], cancellationToken);
            lines.Add(response);
            if (priceTime is not null)
            {
                asOf.Add(priceTime.Value);
            }
        }

        bool allPriced = lines.All(line => line.ExtendedPrice is not null);
        return new CartResponse(
            cart.Id,
            cart.CustomerId,
            cart.ShipToId,
            Currency,
            lines,
            allPriced ? lines.Sum(line => line.ExtendedPrice!.Value) : null,
            asOf.Count == 0 ? null : asOf.Min(),
            updatedAt,
            agentPreparedAt is not null,
            agentPreparedAt);
    }

    /// <summary>Prices one line and shapes its document.</summary>
    public async Task<CartLineResponse> PresentLineAsync(string customerId, string shipToId, CartLine line, CancellationToken cancellationToken)
    {
        Product product = await catalog.FindAsync(line.ProductId, cancellationToken)
            ?? throw new InvalidOperationException($"Cart line {line.Id} names unknown product '{line.ProductId}'.");
        return (await PriceLineAsync(customerId, shipToId, line, product, cancellationToken)).Response;
    }

    private async Task<(CartLineResponse Response, DateTimeOffset? AsOf)> PriceLineAsync(string customerId, string shipToId, CartLine line, Product product, CancellationToken cancellationToken)
    {
        PriceOutcome? price = await prices.TryGetAsync(customerId, shipToId, line.ProductId, line.Uom, line.Qty, cancellationToken);
        decimal? unitPrice = price is null ? null : price.UnitPrice + (line.Configuration?.AdderTotal ?? 0m);
        decimal? extended = unitPrice is null ? null : Math.Round(unitPrice.Value * line.Qty, 2, MidpointRounding.ToEven);
        return (
            new CartLineResponse(
                line.Id,
                line.ProductId,
                product.Name,
                line.Uom,
                line.Qty,
                unitPrice,
                extended,
                price?.Source,
                LineConfigurationResponse.From(line.Configuration)),
            price?.AsOf);
    }
}
