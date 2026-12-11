using System.Diagnostics;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Api.Erp;
using DealerQuoteToOrder.Domain.Customers;
using DealerQuoteToOrder.Domain.Seed;
using DealerQuoteToOrder.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace DealerQuoteToOrder.Api.Data;

/// <summary>
/// Loads the embedded seed snapshot into the database: once at startup when the database is empty,
/// and on demand for the ops reset, which wipes and reseeds inside one transaction.
/// </summary>
public sealed class DatabaseSeeder(AppDbContext db, IErpClient erp, ILogger<DatabaseSeeder> logger)
{
    /// <summary>Applies pending migrations and seeds when no customer exists yet.</summary>
    public async Task MigrateAndSeedIfEmptyAsync(CancellationToken cancellationToken)
    {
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
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        await db.OrderEvents.ExecuteDeleteAsync(cancellationToken);
        await db.OrderLines.ExecuteDeleteAsync(cancellationToken);
        await db.Outbox.ExecuteDeleteAsync(cancellationToken);
        await db.Orders.ExecuteDeleteAsync(cancellationToken);
        await db.CartLines.ExecuteDeleteAsync(cancellationToken);
        await db.Carts.ExecuteDeleteAsync(cancellationToken);
        await db.PriceCache.ExecuteDeleteAsync(cancellationToken);
        await db.InventoryCache.ExecuteDeleteAsync(cancellationToken);
        await db.Products.ExecuteDeleteAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync("DELETE FROM sqlite_sequence WHERE name IN ('Orders', 'OrderEvents', 'Outbox', 'PriceCache')", cancellationToken);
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
        };
        await ResetErpAsync(cancellationToken);
        clock.Stop();
        logger.LogInformation("Demo reset completed in {DurationMs} ms", clock.ElapsedMilliseconds);
        return new ResetOutcome(DateTimeOffset.UtcNow, (int)clock.ElapsedMilliseconds, counts);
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

        await db.Settings.AddAsync(
            new StorefrontSettingsEntity
            {
                RealTimePricing = seed.Settings.RealTimePricing,
                RealTimeInventory = seed.Settings.RealTimeInventory,
                StorefrontAccess = seed.Settings.StorefrontAccess.ToString(),
                EnableWebMcpTools = seed.Settings.EnableWebMcpTools,
                Brand = seed.Settings.Brand,
                DemoBadge = seed.Settings.DemoBadge,
            },
            cancellationToken);
    }
}
