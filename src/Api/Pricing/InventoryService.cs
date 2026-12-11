using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Api.Erp;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Pricing;

/// <summary>Availability per warehouse through the ERP, with the same live-then-stale rule as prices.</summary>
public sealed class InventoryService(IErpClient erp, AppDbContext db, TimeProvider clock, ILogger<InventoryService> logger)
{
    private readonly Dictionary<string, ErpBusinessException> rejections = new(StringComparer.Ordinal);
    private bool erpUnavailable;

    /// <summary>Gets the ERP business error that made <see cref="TryGetAsync"/> return null for a product, or null when the ERP gave none.</summary>
    public ErpBusinessException? RejectionFor(string productId) => rejections.GetValueOrDefault(productId);

    /// <summary>Gets live availability, else the cached answer, else null.</summary>
    public async Task<InventoryResultResponse?> TryGetAsync(string productId, IReadOnlyDictionary<string, string> warehouseNames, CancellationToken cancellationToken)
    {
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

        InventoryCacheEntity? row = await db.InventoryCache.SingleOrDefaultAsync(cached => cached.ProductId == productId, cancellationToken);
        return row is null
            ? null
            : new InventoryResultResponse(productId, JsonColumns.Read<List<WarehouseAvailabilityResponse>>(row.WarehousesJson), AnswerSource.Stale, row.AsOf);
    }

    private async Task StoreAsync(string productId, List<WarehouseAvailabilityResponse> warehouses, DateTimeOffset asOf, CancellationToken cancellationToken)
    {
        InventoryCacheEntity? row = await db.InventoryCache.SingleOrDefaultAsync(cached => cached.ProductId == productId, cancellationToken);
        if (row is null)
        {
            db.InventoryCache.Add(new InventoryCacheEntity { ProductId = productId, WarehousesJson = JsonColumns.Write(warehouses), AsOf = asOf });
        }
        else
        {
            row.WarehousesJson = JsonColumns.Write(warehouses);
            row.AsOf = asOf;
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
