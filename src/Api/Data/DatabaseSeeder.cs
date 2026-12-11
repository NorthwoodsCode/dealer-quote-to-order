using System.Diagnostics;
using DealerQuoteToOrder.Api.Agent;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Api.Edi;
using DealerQuoteToOrder.Api.Erp;
using DealerQuoteToOrder.Api.Outbox;
using DealerQuoteToOrder.Api.Pricing;
using DealerQuoteToOrder.Domain.Customers;
using DealerQuoteToOrder.Domain.Seed;
using DealerQuoteToOrder.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Polly.CircuitBreaker;

namespace DealerQuoteToOrder.Api.Data;

/// <summary>
/// Loads the embedded seed snapshot into the database: once at startup when the database is empty,
/// and on demand for the ops reset, which wipes and reseeds inside one transaction.
/// </summary>
public sealed class DatabaseSeeder(
    AppDbContext db,
    IErpClient erp,
    IntegrationLog integrationLog,
    DemoMode demoMode,
    PriceService prices,
    InventoryService inventory,
    CircuitBreakerManualControl breaker,
    EdiOptions edi,
    AgentReplayRunner replay,
    AgentRateLimiter agentLimiter,
    ILogger<DatabaseSeeder> logger)
{
    private static readonly string[] WarmedCustomers = ["HOMETOWN", "LAKESIDE"];

    /// <summary>Applies pending migrations and seeds when no customer exists yet.</summary>
    public async Task MigrateAndSeedIfEmptyAsync(CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", cancellationToken);
        await db.Database.MigrateAsync(cancellationToken);
        if (await db.Customers.AnyAsync(cancellationToken))
        {
            if (!await db.Products.AnyAsync(cancellationToken))
            {
                db.Products.AddRange(SeedData.Load().Products.Select(ProductMapping.ToEntity));
                await db.SaveChangesAsync(cancellationToken);
                logger.LogInformation("Seeded the catalog into an existing database");
            }

            return;
        }

        await InsertSeedAsync(SeedData.Load(), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded an empty database");
    }

    /// <summary>Deletes every row and reinserts the seed in one transaction.</summary>
    /// <returns>Row counts per table after the reseed and the elapsed time.</returns>
    public async Task<ResetOutcome> ResetAsync(CancellationToken cancellationToken)
    {
        Stopwatch clock = Stopwatch.StartNew();
        await replay.CancelAndWaitAsync();
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        await db.AgentAudit.ExecuteDeleteAsync(cancellationToken);
        await db.EdiLineVariances.ExecuteDeleteAsync(cancellationToken);
        await db.EdiDocuments.ExecuteDeleteAsync(cancellationToken);
        await db.EdiControlNumbers.ExecuteDeleteAsync(cancellationToken);
        await db.EdiSsccSerials.ExecuteDeleteAsync(cancellationToken);
        await db.OrderEvents.ExecuteDeleteAsync(cancellationToken);
        await db.OrderLines.ExecuteDeleteAsync(cancellationToken);
        await db.Outbox.ExecuteDeleteAsync(cancellationToken);
        await db.IntegrationLog.ExecuteDeleteAsync(cancellationToken);
        await db.Orders.ExecuteDeleteAsync(cancellationToken);
        await db.CartLines.ExecuteDeleteAsync(cancellationToken);
        await db.Carts.ExecuteDeleteAsync(cancellationToken);
        await db.PriceCache.ExecuteDeleteAsync(cancellationToken);
        await db.InventoryCache.ExecuteDeleteAsync(cancellationToken);
        await db.Products.ExecuteDeleteAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync("DELETE FROM sqlite_sequence WHERE name IN ('Orders', 'OrderEvents', 'Outbox', 'PriceCache', 'IntegrationLog', 'EdiDocuments', 'EdiLineVariances', 'AgentAudit')", cancellationToken);
        await db.Users.ExecuteDeleteAsync(cancellationToken);
        await db.ShipTos.ExecuteDeleteAsync(cancellationToken);
        await db.Customers.ExecuteDeleteAsync(cancellationToken);
        await db.Warehouses.ExecuteDeleteAsync(cancellationToken);
        await db.Settings.ExecuteDeleteAsync(cancellationToken);
        db.ChangeTracker.Clear();

        await InsertSeedAsync(SeedData.Load(), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        Dictionary<string, int> counts = new()
        {
            ["customers"] = await db.Customers.CountAsync(cancellationToken),
            ["shipTos"] = await db.ShipTos.CountAsync(cancellationToken),
            ["users"] = await db.Users.CountAsync(cancellationToken),
            ["warehouses"] = await db.Warehouses.CountAsync(cancellationToken),
            ["settings"] = await db.Settings.CountAsync(cancellationToken),
            ["products"] = await db.Products.CountAsync(cancellationToken),
            ["carts"] = await db.Carts.CountAsync(cancellationToken),
            ["orders"] = await db.Orders.CountAsync(cancellationToken),
            ["outbox"] = await db.Outbox.CountAsync(cancellationToken),
            ["agentAudit"] = await db.AgentAudit.CountAsync(cancellationToken),
        };
        ClearEdiFolders();
        demoMode.Reset();
        agentLimiter.Reset();
        using (integrationLog.Suppress())
        {
            await ResetErpAsync(cancellationToken);
            await breaker.CloseAsync(cancellationToken);
            await WarmCachesAsync(cancellationToken);
        }

        counts["priceCache"] = await db.PriceCache.CountAsync(cancellationToken);
        counts["inventoryCache"] = await db.InventoryCache.CountAsync(cancellationToken);
        await db.IntegrationLog.ExecuteDeleteAsync(cancellationToken);
        clock.Stop();
        logger.LogInformation("Demo reset completed in {DurationMs} ms", clock.ElapsedMilliseconds);
        return new ResetOutcome(DateTimeOffset.UtcNow, (int)clock.ElapsedMilliseconds, counts);
    }

    private void ClearEdiFolders()
    {
        foreach (string folder in new[] { "outbox", "inbox" })
        {
            string root = Path.Combine(edi.Root, folder);
            if (!Directory.Exists(root))
            {
                continue;
            }

            foreach (string partner in Directory.EnumerateDirectories(root))
            {
                if (folder == "outbox")
                {
                    DeleteFiles(partner);
                    continue;
                }

                foreach (string archive in new[] { "processed", "failed" })
                {
                    DeleteFiles(Path.Combine(partner, archive));
                }
            }
        }
    }

    private static void DeleteFiles(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return;
        }

        foreach (string file in Directory.EnumerateFiles(folder))
        {
            File.Delete(file);
        }
    }

    private async Task WarmCachesAsync(CancellationToken cancellationToken)
    {
        List<(string Id, string BaseUom)> products = [.. (await db.Products.AsNoTracking().OrderBy(product => product.Id).Select(product => new { product.Id, product.BaseUom }).ToListAsync(cancellationToken))
            .Select(product => (product.Id, product.BaseUom))];
        Dictionary<string, string> warehouses = await db.Warehouses.AsNoTracking().ToDictionaryAsync(warehouse => warehouse.Id, warehouse => warehouse.Name, cancellationToken);
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        foreach ((string productId, string baseUom) in products)
        {
            foreach (string customerId in WarmedCustomers)
            {
                await prices.TryGetAsync(customerId, null, productId, baseUom, 1, cancellationToken);
            }

            await inventory.TryGetAsync(productId, warehouses, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        db.ChangeTracker.Clear();
        if (await db.PriceCache.AnyAsync(cancellationToken) is false)
        {
            logger.LogWarning("The caches were not pre-warmed: the ERP did not answer");
        }
    }

    private async Task ResetErpAsync(CancellationToken cancellationToken)
    {
        try
        {
            await erp.ResetAsync(cancellationToken);
        }
        catch (ErpUnavailableException exception)
        {
            logger.LogWarning(exception, "The ERP mock could not be reset; the local reset still succeeded");
        }
    }

    private async Task InsertSeedAsync(SeedSnapshot seed, CancellationToken cancellationToken)
    {
        foreach (Customer customer in seed.Customers)
        {
            await db.Customers.AddAsync(
                new CustomerEntity
                {
                    Id = customer.Id,
                    Name = customer.Name,
                    IsEdiPartner = customer.IsEdiPartner,
                    ShipTos = customer.ShipTos.Select(shipTo => new ShipToEntity
                    {
                        Id = shipTo.Id,
                        CustomerId = customer.Id,
                        Name = shipTo.Name,
                        Line1 = shipTo.Address.Line1,
                        City = shipTo.Address.City,
                        State = shipTo.Address.State,
                        PostalCode = shipTo.Address.PostalCode,
                        Country = shipTo.Address.Country,
                        IsDefault = shipTo.IsDefault,
                        PartnerLocationCode = shipTo.PartnerLocationCode,
                    }).ToList(),
                },
                cancellationToken);
        }

        foreach (DemoUser user in seed.Users)
        {
            await db.Users.AddAsync(
                new DemoUserEntity
                {
                    Email = user.Email,
                    DisplayName = user.DisplayName,
                    Role = RoleNames.ToWire(user.Role),
                    CustomerId = user.CustomerId,
                },
                cancellationToken);
        }

        foreach (Domain.Inventory.Warehouse warehouse in seed.Warehouses)
        {
            await db.Warehouses.AddAsync(
                new WarehouseEntity { Id = warehouse.Id, Name = warehouse.Name, City = warehouse.City, State = warehouse.State },
                cancellationToken);
        }

        db.Products.AddRange(seed.Products.Select(ProductMapping.ToEntity));
        db.Orders.Add(SeedHistoryOrder.Build(seed));

        await db.Settings.AddAsync(
            new StorefrontSettingsEntity
            {
                RealTimePricing = seed.Settings.RealTimePricing,
                RealTimeInventory = seed.Settings.RealTimeInventory,
                StorefrontAccess = seed.Settings.StorefrontAccess.ToString(),
                EnableWebMcpTools = seed.Settings.EnableWebMcpTools,
                AgentToolsEnabled = seed.Settings.AgentToolsEnabled,
                Brand = seed.Settings.Brand,
                DemoBadge = seed.Settings.DemoBadge,
            },
            cancellationToken);
    }
}
