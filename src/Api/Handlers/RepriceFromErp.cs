using DealerQuoteToOrder.Api.Catalog;
using DealerQuoteToOrder.Api.Erp;
using DealerQuoteToOrder.Api.Pricing;
using DealerQuoteToOrder.Domain.Carts;
using DealerQuoteToOrder.Domain.Catalog;
using DealerQuoteToOrder.Domain.Handlers;
using DealerQuoteToOrder.Domain.Orders;

namespace DealerQuoteToOrder.Api.Handlers;

/// <summary>
/// Step 600: prices every line from the ERP, live or from the cache. A cached price marks the order as
/// needing price confirmation at dispatch; with no price at all the submit fails with <see cref="ErpUnavailableException"/>.
/// </summary>
public sealed class RepriceFromErp(PriceService prices, ProductCatalog catalog) : HandlerBase<SubmitOrderParameter, SubmitOrderResult>
{
    /// <inheritdoc />
    public override int Order => 600;

    /// <inheritdoc />
    public override async Task<SubmitOrderResult> ExecuteAsync(SubmitOrderParameter parameter, SubmitOrderResult result, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        ArgumentNullException.ThrowIfNull(result);
        result.Timeline.Add(nameof(RepriceFromErp));

        if (!result.Failed)
        {
            IReadOnlyDictionary<string, Product> products = await catalog.FindManyAsync(parameter.Cart.Lines.Select(line => line.ProductId), ct);
            int number = 0;
            foreach (CartLine line in parameter.Cart.Lines)
            {
                number++;
                PriceOutcome price = await prices.TryGetAsync(parameter.CustomerId, line.ProductId, line.Uom, line.Qty, ct)
                    ?? throw new ErpUnavailableException($"The ERP did not answer and no cached price exists for {line.ProductId} ({line.Uom} x {line.Qty}).");
                if (price.Source == AnswerSource.Stale)
                {
                    result.PriceConfirmedAtDispatch = true;
                }

                decimal unitPrice = price.UnitPrice + (line.Configuration?.AdderTotal ?? 0m);
                result.PricedLines.Add(new OrderLine(
                    number,
                    line.ProductId,
                    products[line.ProductId].Name,
                    line.Uom,
                    line.Qty,
                    unitPrice,
                    Math.Round(unitPrice * line.Qty, 2, MidpointRounding.ToEven),
                    line.Configuration));
            }
        }

        return await NextAsync(parameter, result, ct);
    }
}
