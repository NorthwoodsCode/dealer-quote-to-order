using DealerQuoteToOrder.Api.Carts;
using DealerQuoteToOrder.Api.Catalog;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Domain.Carts;
using DealerQuoteToOrder.Domain.Catalog;
using DealerQuoteToOrder.Domain.Handlers;
using DealerQuoteToOrder.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Handlers;

/// <summary>
/// Step 500: the cart must not be empty, every line must name a known product sold in its unit with a quantity from 1 to 9999,
/// configured lines must still validate with zero violations, and the ship-to must belong to the customer.
/// Reports every problem and continues so the buyer sees them all.
/// </summary>
public sealed class ValidateCart(AppDbContext db, ProductCatalog catalog) : HandlerBase<SubmitOrderParameter, SubmitOrderResult>
{
    private const int MaxQuantity = 9999;

    /// <inheritdoc />
    public override int Order => 500;

    /// <inheritdoc />
    public override async Task<SubmitOrderResult> ExecuteAsync(SubmitOrderParameter parameter, SubmitOrderResult result, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        ArgumentNullException.ThrowIfNull(result);
        result.Timeline.Add(nameof(ValidateCart));

        if (parameter.Cart.IsEmpty)
        {
            result.Errors.Add("cart: The cart is empty.");
        }
        else
        {
            IReadOnlyDictionary<string, Product> products = await catalog.FindManyAsync(parameter.Cart.Lines.Select(line => line.ProductId), ct);
            int number = 0;
            foreach (CartLine line in parameter.Cart.Lines)
            {
                number++;
                CheckLine(number, line, products, result);
            }
        }

        bool shipToBelongs = await db.ShipTos.AsNoTracking().AnyAsync(shipTo => shipTo.Id == parameter.ShipToId && shipTo.CustomerId == parameter.CustomerId, ct);
        if (!shipToBelongs)
        {
            result.Errors.Add($"shipTo: '{parameter.ShipToId}' is not a ship-to of this customer.");
        }

        return await NextAsync(parameter, result, ct);
    }

    private static void CheckLine(int number, CartLine line, IReadOnlyDictionary<string, Product> products, SubmitOrderResult result)
    {
        if (!products.TryGetValue(line.ProductId, out Product? product))
        {
            result.Errors.Add($"cart: Line {number} names unknown product '{line.ProductId}'.");
            return;
        }

        if (!product.Sells(line.Uom))
        {
            result.Errors.Add($"cart: Line {number} ({product.Id}) is not sold in unit '{line.Uom}'.");
        }

        if (line.Qty is < 1 or > MaxQuantity)
        {
            result.Errors.Add($"cart: Line {number} ({product.Id}) quantity must be from 1 to {MaxQuantity}.");
        }

        ConfigurationCheck check = LineConfigurations.Check(product, line.Configuration?.Model, line.Configuration?.Selections);
        foreach (string error in check.Errors)
        {
            result.Errors.Add($"cart: Line {number} ({product.Id}) configuration: {error}");
        }
    }
}
