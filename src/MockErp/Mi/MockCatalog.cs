using DealerQuoteToOrder.Domain.Catalog;
using DealerQuoteToOrder.Domain.Inventory;
using DealerQuoteToOrder.Domain.Pricing;
using DealerQuoteToOrder.Domain.Seed;

namespace DealerQuoteToOrder.MockErp.Mi;

/// <summary>The seed snapshot indexed for the pricing and inventory programs; the seed is the single source of ERP data.</summary>
public sealed class MockCatalog
{
    private readonly Dictionary<string, Product> products;
    private readonly Dictionary<(string CustomerId, string ProductId), ContractPrice> prices;

    /// <summary>Loads the embedded seed once.</summary>
    public MockCatalog()
    {
        SeedSnapshot seed = SeedData.Load();
        products = seed.Products.ToDictionary(product => product.Id, StringComparer.Ordinal);
        prices = seed.Prices.ToDictionary(price => (price.CustomerId, price.ProductId));
        Customers = new HashSet<string>(seed.Customers.Select(customer => customer.Id), StringComparer.Ordinal);
        Warehouses = seed.Warehouses;
        Stock = seed.Inventory;
    }

    /// <summary>Customer numbers the ERP knows.</summary>
    public IReadOnlySet<string> Customers { get; }

    /// <summary>Warehouses in seed order.</summary>
    public IReadOnlyList<Warehouse> Warehouses { get; }

    /// <summary>Every stock row.</summary>
    public IReadOnlyList<StockLevel> Stock { get; }

    /// <summary>Finds a product by item number.</summary>
    public Product? FindProduct(string itemNumber) => products.GetValueOrDefault(itemNumber);

    /// <summary>Finds the contract price of a customer for a product.</summary>
    public ContractPrice? FindPrice(string customerId, string itemNumber) => prices.GetValueOrDefault((customerId, itemNumber));
}
