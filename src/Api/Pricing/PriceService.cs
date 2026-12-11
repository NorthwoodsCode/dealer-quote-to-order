using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Api.Erp;
using DealerQuoteToOrder.Domain.Pricing;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Pricing;

/// <summary>Where a price or availability answer came from.</summary>
public static class AnswerSource
{
    /// <summary>The ERP answered just now.</summary>
    public const string Live = "live";

    /// <summary>A recent answer from the cache, served without asking the ERP.</summary>
    public const string Cache = "cache";

    /// <summary>The ERP failed; the last cached answer is served with its original time.</summary>
    public const string Stale = "stale";
}

/// <summary>A price with its provenance.</summary>
/// <param name="UnitPrice">Contract unit price.</param>
/// <param name="ExtendedPrice">Line amount.</param>
/// <param name="ListPrice">List price per unit.</param>
/// <param name="Currency">ISO currency code.</param>
/// <param name="Breaks">Quantity breaks, ascending.</param>
/// <param name="Source"><see cref="AnswerSource.Live"/>, <see cref="AnswerSource.Cache"/> or <see cref="AnswerSource.Stale"/>.</param>
/// <param name="AsOf">When the ERP gave this answer.</param>
public sealed record PriceOutcome(
    decimal UnitPrice,
    decimal ExtendedPrice,
    decimal ListPrice,
    string Currency,
    IReadOnlyList<PriceBreak> Breaks,
    string Source,
    DateTimeOffset AsOf);

/// <summary>
/// Prices a line through the ERP and keeps the last answer per customer, ship-to, warehouse, product, unit, currency and quantity.
/// An answer younger than the cache TTL is served as <c>cache</c> without an ERP call; when the ERP fails the cached answer
/// is served as <c>stale</c>; with no cache the result is null and the caller decides.
/// After one failure the service stops calling the ERP for the rest of its (request-scoped) lifetime.
/// </summary>
public sealed class PriceService(IErpClient erp, AppDbContext db, TimeProvider clock, PricingOptions options, ILogger<PriceService> logger)
{
    private readonly Dictionary<string, ErpBusinessException> rejections = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> defaultShipTos = new(StringComparer.Ordinal);
    private bool erpUnavailable;

    /// <summary>Gets the ERP business error that made <see cref="TryGetAsync"/> return null for a product, or null when the ERP gave none.</summary>
    public ErpBusinessException? RejectionFor(string productId) => rejections.GetValueOrDefault(productId);

    /// <summary>
    /// Gets a cached price younger than the TTL, else a live price, else the stale cached one, else null.
    /// A null <paramref name="shipToId"/> means the customer's default ship-to, which is what a signed-in session carries.
    /// </summary>
    public async Task<PriceOutcome?> TryGetAsync(string customerId, string? shipToId, string productId, string uom, int qty, CancellationToken cancellationToken)
    {
        string shipTo = shipToId ?? await DefaultShipToAsync(customerId, cancellationToken);
        PriceCacheEntity? row = await FindAsync(customerId, shipTo, productId, uom, qty, cancellationToken);
        if (row is not null && clock.GetUtcNow() - row.AsOf < options.CacheTtl)
        {
            return ToOutcome(row, AnswerSource.Cache);
        }

        if (!erpUnavailable)
        {
            try
            {
                ErpPrice price = await erp.GetPriceAsync(customerId, productId, uom, qty, cancellationToken);
                IReadOnlyList<ErpPriceBreak> breaks = await erp.ListPriceBreaksAsync(customerId, productId, uom, cancellationToken);
                PriceOutcome live = new(
                    price.UnitPrice,
                    price.ExtendedPrice,
                    price.ListPrice,
                    price.Currency,
                    [.. breaks.Select(priceBreak => new PriceBreak(priceBreak.MinQty, priceBreak.UnitPrice))],
                    AnswerSource.Live,
                    clock.GetUtcNow());
                await StoreAsync(customerId, shipTo, productId, uom, qty, live, cancellationToken);
                return live;
            }
            catch (ErpBusinessException exception)
            {
                rejections[productId] = exception;
                logger.LogWarning(exception, "The ERP rejected the price request for {ProductId} with {Code}", productId, exception.Code);
                return null;
            }
            catch (ErpUnavailableException exception)
            {
                erpUnavailable = true;
                logger.LogWarning(exception, "The ERP is unavailable; serving cached prices where they exist");
            }
        }

        return row is null ? null : ToOutcome(row, AnswerSource.Stale);
    }

    private static PriceOutcome ToOutcome(PriceCacheEntity row, string source) =>
        new(row.UnitPrice, row.ExtendedPrice, row.ListPrice, row.Currency, JsonColumns.Read<List<PriceBreak>>(row.BreaksJson), source, row.AsOf);

    private async Task<string> DefaultShipToAsync(string customerId, CancellationToken cancellationToken)
    {
        if (!defaultShipTos.TryGetValue(customerId, out string? shipTo))
        {
            shipTo = await db.ShipTos.AsNoTracking()
                .Where(candidate => candidate.CustomerId == customerId && candidate.IsDefault)
                .Select(candidate => candidate.Id)
                .SingleAsync(cancellationToken);
            defaultShipTos[customerId] = shipTo;
        }

        return shipTo;
    }

    private Task<PriceCacheEntity?> FindAsync(string customerId, string shipToId, string productId, string uom, int qty, CancellationToken cancellationToken) =>
        db.PriceCache.SingleOrDefaultAsync(
            cached => cached.CustomerId == customerId
                && cached.ShipToId == shipToId
                && cached.WarehouseId == ErpDefaults.Warehouse
                && cached.ProductId == productId
                && cached.Uom == uom
                && cached.Currency == ErpDefaults.Currency
                && cached.Qty == qty,
            cancellationToken);

    private async Task StoreAsync(string customerId, string shipToId, string productId, string uom, int qty, PriceOutcome outcome, CancellationToken cancellationToken)
    {
        // Two requests can price the same line at the same moment (a product page and the cart badge,
        // for example). Both see no row and both insert; the second insert hits the unique index. The
        // loser detaches its row and updates the winner's instead, so a cache write never fails a request.
        if (!await TryStoreAsync(customerId, shipToId, productId, uom, qty, outcome, tolerateConflict: true, cancellationToken))
        {
            await TryStoreAsync(customerId, shipToId, productId, uom, qty, outcome, tolerateConflict: false, cancellationToken);
        }
    }

    private async Task<bool> TryStoreAsync(string customerId, string shipToId, string productId, string uom, int qty, PriceOutcome outcome, bool tolerateConflict, CancellationToken cancellationToken)
    {
        PriceCacheEntity? row = await FindAsync(customerId, shipToId, productId, uom, qty, cancellationToken);
        bool inserting = row is null;
        if (row is null)
        {
            row = new PriceCacheEntity
            {
                CustomerId = customerId,
                ShipToId = shipToId,
                WarehouseId = ErpDefaults.Warehouse,
                ProductId = productId,
                Uom = uom,
                Qty = qty,
                UnitPrice = outcome.UnitPrice,
                ExtendedPrice = outcome.ExtendedPrice,
                ListPrice = outcome.ListPrice,
                Currency = ErpDefaults.Currency,
                BreaksJson = JsonColumns.Write(outcome.Breaks),
                AsOf = outcome.AsOf,
            };
            db.PriceCache.Add(row);
        }
        else
        {
            row.UnitPrice = outcome.UnitPrice;
            row.ExtendedPrice = outcome.ExtendedPrice;
            row.ListPrice = outcome.ListPrice;
            row.BreaksJson = JsonColumns.Write(outcome.Breaks);
            row.AsOf = outcome.AsOf;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException) when (inserting && tolerateConflict)
        {
            db.Entry(row).State = EntityState.Detached;
            return false;
        }
    }
}
