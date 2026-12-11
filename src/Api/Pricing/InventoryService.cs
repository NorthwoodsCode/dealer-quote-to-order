using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Api.Erp;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Pricing;

/// <summary>Availability per warehouse through the ERP, with the same cache, live and stale rules as prices (the TTL is shared).</summary>
public sealed class InventoryService(IErpClient erp, AppDbContext db, TimeProvider clock, PricingOptions options, ILogger<InventoryService> logger)
{
    private readonly Dictionary<string, ErpBusinessException> rejections = new(StringComparer.Ordinal);
    private bool erpUnavailable;

    /// <summary>Gets the ERP business error that made <see cref="TryGetAsync"/> return null for a product, or null when the ERP gave none.</summary>
    public ErpBusinessException? RejectionFor(string productId) => rejections.GetValueOrDefault(productId);

    /// <summary>Gets cached availability younger than the TTL, else live availability, else the stale cached answer, else null.</summary>
    public async Task<InventoryResultResponse?> TryGetAsync(string productId, IReadOnlyDictionary<string, string> warehouseNames, CancellationToken cancellationToken)
    {
        InventoryCacheEntity? row = await db.InventoryCache.SingleOrDefaultAsync(cached => cached.ProductId == productId, cancellationToken);
        if (row is not null && clock.GetUtcNow() - row.AsOf < options.CacheTtl)
        {
            return new InventoryResultResponse(productId, JsonColumns.Read<List<WarehouseAvailabilityResponse>>(row.WarehousesJson), AnswerSource.Cache, row.AsOf);
        }

        if (!erpUnavailable)
        {
            try
            {
                IReadOnlyList<ErpStock> stock = await erp.GetAvailabilityAsync(productId, cancellationToken);
                List<WarehouseAvailabilityResponse> warehouses =
                [
                    .. stock.Select(level => new WarehouseAvailabilityResponse(level.WarehouseId, warehouseNames.GetValueOrDefault(level.WarehouseId, level.WarehouseId), level.Quantity, level.Uom)),
                ];
                DateTimeOffset now = clock.GetUtcNow();
                await StoreAsync(productId, warehouses, now, cancellationToken);
                return new InventoryResultResponse(productId, warehouses, AnswerSource.Live, now);
            }
            catch (ErpBusinessException exception)
            {
                rejections[productId] = exception;
                logger.LogWarning(exception, "The ERP rejected the availability request for {ProductId} with {Code}", productId, exception.Code);
                return null;
            }
            catch (ErpUnavailableException exception)
            {
                erpUnavailable = true;
                logger.LogWarning(exception, "The ERP is unavailable; serving cached availability where it exists");
            }
        }

        return row is null
            ? null
            : new InventoryResultResponse(productId, JsonColumns.Read<List<WarehouseAvailabilityResponse>>(row.WarehousesJson), AnswerSource.Stale, row.AsOf);
    }

    private async Task StoreAsync(string productId, List<WarehouseAvailabilityResponse> warehouses, DateTimeOffset asOf, CancellationToken cancellationToken)
    {
        // Same race as the price cache: two concurrent requests may both insert the product's row;
        // the loser detaches its row and updates the winner's instead.
        if (!await TryStoreAsync(productId, warehouses, asOf, tolerateConflict: true, cancellationToken))
        {
            await TryStoreAsync(productId, warehouses, asOf, tolerateConflict: false, cancellationToken);
        }
    }

    private async Task<bool> TryStoreAsync(string productId, List<WarehouseAvailabilityResponse> warehouses, DateTimeOffset asOf, bool tolerateConflict, CancellationToken cancellationToken)
    {
        InventoryCacheEntity? row = await db.InventoryCache.SingleOrDefaultAsync(cached => cached.ProductId == productId, cancellationToken);
        bool inserting = row is null;
        if (row is null)
        {
            row = new InventoryCacheEntity { ProductId = productId, WarehousesJson = JsonColumns.Write(warehouses), AsOf = asOf };
            db.InventoryCache.Add(row);
        }
        else
        {
            row.WarehousesJson = JsonColumns.Write(warehouses);
            row.AsOf = asOf;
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
