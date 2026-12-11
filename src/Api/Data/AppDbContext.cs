using DealerQuoteToOrder.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Data;

/// <summary>EF Core context over the SQLite demo database.</summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    /// <summary>Dealer accounts.</summary>
    public DbSet<CustomerEntity> Customers => Set<CustomerEntity>();

    /// <summary>Ship-to locations.</summary>
    public DbSet<ShipToEntity> ShipTos => Set<ShipToEntity>();

    /// <summary>Demo users.</summary>
    public DbSet<DemoUserEntity> Users => Set<DemoUserEntity>();

    /// <summary>Distribution centers.</summary>
    public DbSet<WarehouseEntity> Warehouses => Set<WarehouseEntity>();

    /// <summary>The storefront settings singleton.</summary>
    public DbSet<StorefrontSettingsEntity> Settings => Set<StorefrontSettingsEntity>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CustomerEntity>(customer =>
        {
            customer.ToTable("Customers");
            customer.HasKey(c => c.Id);
            customer.Property(c => c.Id).HasMaxLength(32);
            customer.Property(c => c.Name).HasMaxLength(100);
            customer.HasMany(c => c.ShipTos).WithOne().HasForeignKey(s => s.CustomerId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ShipToEntity>(shipTo =>
        {
            shipTo.ToTable("ShipTos");
            shipTo.HasKey(s => s.Id);
            shipTo.Property(s => s.Id).HasMaxLength(32);
            shipTo.Property(s => s.CustomerId).HasMaxLength(32);
            shipTo.Property(s => s.Name).HasMaxLength(100);
            shipTo.Property(s => s.Line1).HasMaxLength(200);
            shipTo.Property(s => s.City).HasMaxLength(100);
            shipTo.Property(s => s.State).HasMaxLength(2);
            shipTo.Property(s => s.PostalCode).HasMaxLength(10);
            shipTo.Property(s => s.Country).HasMaxLength(2);
            shipTo.Property(s => s.PartnerLocationCode).HasMaxLength(20);
            shipTo.HasIndex(s => new { s.CustomerId, s.IsDefault });
        });

        modelBuilder.Entity<DemoUserEntity>(user =>
        {
            user.ToTable("Users");
            user.HasKey(u => u.Email);
            user.Property(u => u.Email).HasMaxLength(254);
            user.Property(u => u.DisplayName).HasMaxLength(100);
            user.Property(u => u.Role).HasMaxLength(16);
            user.Property(u => u.CustomerId).HasMaxLength(32);
            user.HasOne<CustomerEntity>().WithMany().HasForeignKey(u => u.CustomerId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<WarehouseEntity>(warehouse =>
        {
            warehouse.ToTable("Warehouses");
            warehouse.HasKey(w => w.Id);
            warehouse.Property(w => w.Id).HasMaxLength(8);
            warehouse.Property(w => w.Name).HasMaxLength(100);
            warehouse.Property(w => w.City).HasMaxLength(100);
            warehouse.Property(w => w.State).HasMaxLength(2);
        });

        modelBuilder.Entity<StorefrontSettingsEntity>(settings =>
        {
            settings.ToTable("Settings");
            settings.HasKey(s => s.Id);
            settings.Property(s => s.Id).ValueGeneratedNever();
            settings.Property(s => s.StorefrontAccess).HasMaxLength(64);
            settings.Property(s => s.Brand).HasMaxLength(100);
            settings.Property(s => s.DemoBadge).HasMaxLength(100);
        });
    }
}
