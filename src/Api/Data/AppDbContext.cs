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

    /// <summary>Catalog products.</summary>
    public DbSet<ProductEntity> Products => Set<ProductEntity>();

    /// <summary>Carts, one per customer.</summary>
    public DbSet<CartEntity> Carts => Set<CartEntity>();

    /// <summary>Cart lines.</summary>
    public DbSet<CartLineEntity> CartLines => Set<CartLineEntity>();

    /// <summary>Orders.</summary>
    public DbSet<OrderEntity> Orders => Set<OrderEntity>();

    /// <summary>Order lines.</summary>
    public DbSet<OrderLineEntity> OrderLines => Set<OrderLineEntity>();

    /// <summary>Order timeline events.</summary>
    public DbSet<OrderEventEntity> OrderEvents => Set<OrderEventEntity>();

    /// <summary>The outbox of ERP deliveries.</summary>
    public DbSet<OutboxMessageEntity> Outbox => Set<OutboxMessageEntity>();

    /// <summary>Cached ERP prices.</summary>
    public DbSet<PriceCacheEntity> PriceCache => Set<PriceCacheEntity>();

    /// <summary>ERP calls the Api made, one row per attempt.</summary>
    public DbSet<IntegrationLogEntity> IntegrationLog => Set<IntegrationLogEntity>();

    /// <summary>Cached ERP availability.</summary>
    public DbSet<InventoryCacheEntity> InventoryCache => Set<InventoryCacheEntity>();

    /// <summary>EDI documents received and sent.</summary>
    public DbSet<EdiDocumentEntity> EdiDocuments => Set<EdiDocumentEntity>();

    /// <summary>Price variance rows recorded for inbound purchase orders.</summary>
    public DbSet<EdiLineVarianceEntity> EdiLineVariances => Set<EdiLineVarianceEntity>();

    /// <summary>One row per agent tool call, whatever its outcome.</summary>
    public DbSet<AgentAuditEntity> AgentAudit => Set<AgentAuditEntity>();

    /// <summary>Outbound control number counters.</summary>
    public DbSet<EdiControlNumberEntity> EdiControlNumbers => Set<EdiControlNumberEntity>();

    /// <summary>SSCC serial counters.</summary>
    public DbSet<EdiSsccSerialEntity> EdiSsccSerials => Set<EdiSsccSerialEntity>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ConfigureCommerce(modelBuilder);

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
            settings.Property(s => s.AgentToolsEnabled).HasDefaultValue(true);
            settings.Property(s => s.Brand).HasMaxLength(100);
            settings.Property(s => s.DemoBadge).HasMaxLength(100);
        });
    }

    private static void ConfigureCommerce(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProductEntity>(product =>
        {
            product.ToTable("Products");
            product.HasKey(p => p.Id);
            product.Property(p => p.Id).HasMaxLength(15);
            product.Property(p => p.Name).HasMaxLength(100);
            product.Property(p => p.Category).HasMaxLength(16);
            product.Property(p => p.Description).HasMaxLength(500);
            product.Property(p => p.BaseUom).HasMaxLength(2);
            product.Property(p => p.ConfiguratorModel).HasMaxLength(32);
            product.HasIndex(p => p.Category);
        });

        modelBuilder.Entity<CartEntity>(cart =>
        {
            cart.ToTable("Carts");
            cart.HasKey(c => c.Id);
            cart.Property(c => c.Id).ValueGeneratedNever();
            cart.Property(c => c.CustomerId).HasMaxLength(32);
            cart.Property(c => c.ShipToId).HasMaxLength(32);
            cart.HasIndex(c => c.CustomerId).IsUnique();
            cart.HasOne<CustomerEntity>().WithMany().HasForeignKey(c => c.CustomerId).OnDelete(DeleteBehavior.Restrict);
            cart.HasMany(c => c.Lines).WithOne().HasForeignKey(l => l.CartId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CartLineEntity>(line =>
        {
            line.ToTable("CartLines");
            line.HasKey(l => l.Id);
            line.Property(l => l.Id).ValueGeneratedNever();
            line.Property(l => l.ProductId).HasMaxLength(15);
            line.Property(l => l.Uom).HasMaxLength(2);
            line.HasIndex(l => new { l.CartId, l.Position });
        });

        modelBuilder.Entity<OrderEntity>(order =>
        {
            order.ToTable("Orders");
            order.HasKey(o => o.Id);
            order.Property(o => o.WebOrderNumber).HasMaxLength(8);
            order.Property(o => o.CustomerId).HasMaxLength(32);
            order.Property(o => o.ShipToId).HasMaxLength(32);
            order.Property(o => o.PoNumber).HasMaxLength(20);
            order.Property(o => o.JobName).HasMaxLength(30);
            order.Property(o => o.Notes).HasMaxLength(500);
            order.Property(o => o.Source).HasConversion<string>().HasMaxLength(16);
            order.Property(o => o.Status).HasConversion<string>().HasMaxLength(16);
            order.Property(o => o.Currency).HasMaxLength(3);
            order.Property(o => o.IdempotencyKey).HasMaxLength(128);
            order.Property(o => o.UserEmail).HasMaxLength(254);
            order.Property(o => o.ErpBatchNumber).HasMaxLength(16);
            order.Property(o => o.ErpOrderNumber).HasMaxLength(16);
            order.Property(o => o.PartnerId).HasMaxLength(32);
            order.Property(o => o.Carrier).HasMaxLength(4);
            order.Property(o => o.CarrierName).HasMaxLength(60);
            order.Property(o => o.BillOfLading).HasMaxLength(30);
            order.Property(o => o.InvoiceNumber).HasMaxLength(20);
            order.HasIndex(o => o.WebOrderNumber).IsUnique();
            order.HasIndex(o => new { o.CustomerId, o.IdempotencyKey }).IsUnique();
            order.HasOne<CustomerEntity>().WithMany().HasForeignKey(o => o.CustomerId).OnDelete(DeleteBehavior.Restrict);
            order.HasMany(o => o.Lines).WithOne().HasForeignKey(l => l.OrderId).OnDelete(DeleteBehavior.Cascade);
            order.HasMany(o => o.Events).WithOne().HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<OrderLineEntity>(line =>
        {
            line.ToTable("OrderLines");
            line.HasKey(l => new { l.OrderId, l.LineNumber });
            line.Property(l => l.ProductId).HasMaxLength(15);
            line.Property(l => l.ProductName).HasMaxLength(100);
            line.Property(l => l.Uom).HasMaxLength(2);
            line.Property(l => l.ErpLineNumber).HasMaxLength(16);
        });

        modelBuilder.Entity<OrderEventEntity>(orderEvent =>
        {
            orderEvent.ToTable("OrderEvents");
            orderEvent.HasKey(e => e.Id);
            orderEvent.Property(e => e.Step).HasMaxLength(32);
            orderEvent.Property(e => e.Message).HasMaxLength(500);
            orderEvent.Property(e => e.TraceId).HasMaxLength(32);
            orderEvent.HasIndex(e => e.OrderId);
        });

        modelBuilder.Entity<OutboxMessageEntity>(outbox =>
        {
            outbox.ToTable("Outbox");
            outbox.HasKey(m => m.Id);
            outbox.Property(m => m.Kind).HasMaxLength(32);
            outbox.Property(m => m.Status).HasConversion<string>().HasMaxLength(16);
            outbox.Property(m => m.Step).HasConversion<string>().HasMaxLength(16);
            outbox.Property(m => m.ErpBatchNumber).HasMaxLength(16);
            outbox.Property(m => m.TraceId).HasMaxLength(32);
            outbox.Property(m => m.LastError).HasMaxLength(500);
            outbox.HasIndex(m => m.Status);
            outbox.HasOne<OrderEntity>().WithMany().HasForeignKey(m => m.OrderId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PriceCacheEntity>(price =>
        {
            price.ToTable("PriceCache");
            price.HasKey(p => p.Id);
            price.Property(p => p.CustomerId).HasMaxLength(32);
            price.Property(p => p.ShipToId).HasMaxLength(32);
            price.Property(p => p.WarehouseId).HasMaxLength(8);
            price.Property(p => p.ProductId).HasMaxLength(15);
            price.Property(p => p.Uom).HasMaxLength(2);
            price.Property(p => p.Currency).HasMaxLength(3);
            price.HasIndex(p => new { p.CustomerId, p.ShipToId, p.WarehouseId, p.ProductId, p.Uom, p.Currency, p.Qty }).IsUnique();
        });

        modelBuilder.Entity<IntegrationLogEntity>(entry =>
        {
            entry.ToTable("IntegrationLog");
            entry.HasKey(e => e.Id);
            entry.Property(e => e.Direction).HasMaxLength(16);
            entry.Property(e => e.Program).HasMaxLength(32);
            entry.Property(e => e.Transaction).HasMaxLength(40);
            entry.Property(e => e.Path).HasMaxLength(200);
            entry.Property(e => e.Outcome).HasMaxLength(16);
            entry.Property(e => e.ErrorCode).HasMaxLength(40);
            entry.Property(e => e.Detail).HasMaxLength(500);
            entry.Property(e => e.TraceId).HasMaxLength(32);
            entry.Property(e => e.SpanId).HasMaxLength(16);
            entry.Property(e => e.WebOrderNumber).HasMaxLength(8);
            entry.HasIndex(e => e.TraceId);
            entry.HasIndex(e => e.WebOrderNumber);
        });

        ConfigureEdi(modelBuilder);

        modelBuilder.Entity<InventoryCacheEntity>(inventory =>
        {
            inventory.ToTable("InventoryCache");
            inventory.HasKey(i => i.ProductId);
            inventory.Property(i => i.ProductId).HasMaxLength(15);
        });
    }

    private static void ConfigureEdi(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<EdiDocumentEntity>(document =>
        {
            document.ToTable("EdiDocuments");
            document.HasKey(d => d.Id);
            document.Property(d => d.PartnerId).HasMaxLength(32);
            document.Property(d => d.Direction).HasMaxLength(8);
            document.Property(d => d.Type).HasMaxLength(8);
            document.Property(d => d.Status).HasMaxLength(16);
            document.Property(d => d.FileName).HasMaxLength(200);
            document.Property(d => d.InterchangeControlNumber).HasMaxLength(9);
            document.Property(d => d.GroupControlNumber).HasMaxLength(9);
            document.Property(d => d.TransactionControlNumber).HasMaxLength(9);
            document.Property(d => d.PoNumber).HasMaxLength(64);
            document.Property(d => d.Summary).HasMaxLength(200);
            document.Property(d => d.TraceId).HasMaxLength(32);
            document.HasIndex(d => new { d.PartnerId, d.PoNumber });
            document.HasIndex(d => d.OrderId);
            document.HasIndex(d => d.RelatedDocumentId);
        });

        modelBuilder.Entity<EdiLineVarianceEntity>(variance =>
        {
            variance.ToTable("EdiLineVariances");
            variance.HasKey(v => v.Id);
            variance.Property(v => v.PartnerId).HasMaxLength(32);
            variance.Property(v => v.PoNumber).HasMaxLength(64);
            variance.Property(v => v.LineNumber).HasMaxLength(20);
            variance.Property(v => v.BuyerPartNumber).HasMaxLength(48);
            variance.Property(v => v.ProductId).HasMaxLength(15);
            variance.Property(v => v.Uom).HasMaxLength(2);
            variance.Property(v => v.Action).HasMaxLength(24);
            variance.HasIndex(v => v.PartnerId);
            variance.HasOne<EdiDocumentEntity>().WithMany().HasForeignKey(v => v.DocumentId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AgentAuditEntity>(audit =>
        {
            audit.ToTable("AgentAudit");
            audit.HasKey(a => a.Id);
            audit.Property(a => a.Channel).HasMaxLength(16);
            audit.Property(a => a.Tool).HasMaxLength(32);
            audit.Property(a => a.Outcome).HasMaxLength(16);
            audit.Property(a => a.CustomerId).HasMaxLength(32);
            audit.Property(a => a.UserEmail).HasMaxLength(254);
            audit.Property(a => a.Reason).HasMaxLength(500);
            audit.Property(a => a.Arguments).HasMaxLength(AgentAuditEntity.MaxArgumentsLength);
            audit.Property(a => a.TraceId).HasMaxLength(32);
            audit.Property(a => a.ReplayTaskId).HasMaxLength(64);
            audit.HasIndex(a => a.At);
        });

        modelBuilder.Entity<EdiControlNumberEntity>(counter =>
        {
            counter.ToTable("EdiControlNumbers");
            counter.HasKey(c => new { c.PartnerId, c.Kind });
            counter.Property(c => c.PartnerId).HasMaxLength(32);
            counter.Property(c => c.Kind).HasMaxLength(3);
        });

        modelBuilder.Entity<EdiSsccSerialEntity>(serial =>
        {
            serial.ToTable("EdiSsccSerials");
            serial.HasKey(s => s.PartnerId);
            serial.Property(s => s.PartnerId).HasMaxLength(32);
        });
    }
}
