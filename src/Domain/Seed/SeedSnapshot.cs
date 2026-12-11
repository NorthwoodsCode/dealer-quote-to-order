using DealerQuoteToOrder.Domain.Catalog;
using DealerQuoteToOrder.Domain.Customers;
using DealerQuoteToOrder.Domain.Inventory;
using DealerQuoteToOrder.Domain.Pricing;
using DealerQuoteToOrder.Domain.Settings;
using DealerQuoteToOrder.Domain.Users;

namespace DealerQuoteToOrder.Domain.Seed;

/// <summary>Everything the demo starts with. Loaded from the embedded JSON files by <see cref="SeedData.Load"/>.</summary>
/// <param name="Customers">Dealers and their ship-tos.</param>
/// <param name="Users">Identities for the sign-in picker.</param>
/// <param name="Warehouses">Distribution centers.</param>
/// <param name="Settings">Storefront flags.</param>
/// <param name="Products">The catalog.</param>
/// <param name="Prices">One contract price per product per customer.</param>
/// <param name="Inventory">Stock per product per warehouse.</param>
public sealed record SeedSnapshot(
    IReadOnlyList<Customer> Customers,
    IReadOnlyList<DemoUser> Users,
    IReadOnlyList<Warehouse> Warehouses,
    StorefrontSettings Settings,
    IReadOnlyList<Product> Products,
    IReadOnlyList<ContractPrice> Prices,
    IReadOnlyList<StockLevel> Inventory);
