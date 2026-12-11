using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using DealerQuoteToOrder.Domain.Catalog;
using DealerQuoteToOrder.Domain.Configurator;
using DealerQuoteToOrder.Domain.Customers;
using DealerQuoteToOrder.Domain.Inventory;
using DealerQuoteToOrder.Domain.Pricing;
using DealerQuoteToOrder.Domain.Settings;
using DealerQuoteToOrder.Domain.Users;

namespace DealerQuoteToOrder.Domain.Seed;

/// <summary>
/// Reads the seed JSON embedded in this assembly. The Api seeder and the preview build both
/// start from this one source, so the two run modes can never drift apart on seed data.
/// </summary>
public static class SeedData
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Loads and validates the embedded seed. Throws <see cref="InvalidDataException"/> when the files contradict each other.</summary>
    /// <returns>A fresh snapshot. Callers may mutate nothing; records are immutable.</returns>
    public static SeedSnapshot Load()
    {
        SeedSnapshot snapshot = new(
            Read<List<Customer>>("seed/customers.json"),
            Read<List<DemoUser>>("seed/users.json"),
            Read<List<Warehouse>>("seed/warehouses.json"),
            Read<StorefrontSettings>("seed/settings.json"),
            Read<List<Product>>("seed/products.json"),
            Read<List<ContractPrice>>("seed/prices.json"),
            Read<List<StockLevel>>("seed/inventory.json"));

        Validate(snapshot);
        return snapshot;
    }

    private static T Read<T>(string resourceName)
    {
        Assembly assembly = typeof(SeedData).Assembly;
        using Stream stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidDataException($"Embedded seed resource '{resourceName}' is missing.");

        return JsonSerializer.Deserialize<T>(stream, JsonOptions)
            ?? throw new InvalidDataException($"Embedded seed resource '{resourceName}' is empty.");
    }

    /// <summary>Checks the snapshot for contradictions between its parts.</summary>
    /// <param name="snapshot">The snapshot to check.</param>
    /// <exception cref="InvalidDataException">The data contradicts itself.</exception>
    public static void Validate(SeedSnapshot snapshot)
    {
        HashSet<string> customerIds = [];
        HashSet<string> shipToIds = [];

        foreach (Customer customer in snapshot.Customers)
        {
            if (!customerIds.Add(customer.Id))
            {
                throw new InvalidDataException($"Customer id '{customer.Id}' appears more than once.");
            }

            int defaults = customer.ShipTos.Count(shipTo => shipTo.IsDefault);
            if (defaults != 1)
            {
                throw new InvalidDataException($"Customer '{customer.Id}' has {defaults} default ship-tos; exactly one is required.");
            }

            foreach (ShipTo shipTo in customer.ShipTos)
            {
                if (!shipToIds.Add(shipTo.Id))
                {
                    throw new InvalidDataException($"Ship-to id '{shipTo.Id}' appears more than once.");
                }
            }
        }

        HashSet<string> emails = [];
        foreach (DemoUser user in snapshot.Users)
        {
            if (!emails.Add(user.Email))
            {
                throw new InvalidDataException($"User email '{user.Email}' appears more than once.");
            }

            bool needsCustomer = user.Role == UserRole.Buyer;
            if (needsCustomer && (user.CustomerId is null || !customerIds.Contains(user.CustomerId)))
            {
                throw new InvalidDataException($"Buyer '{user.Email}' must reference an existing customer.");
            }

            if (!needsCustomer && user.CustomerId is not null)
            {
                throw new InvalidDataException($"Ops user '{user.Email}' must not reference a customer.");
            }
        }

        if (snapshot.Warehouses.Select(warehouse => warehouse.Id).Distinct().Count() != snapshot.Warehouses.Count)
        {
            throw new InvalidDataException("Warehouse ids must be unique.");
        }

        ValidateCatalog(snapshot, customerIds);
    }

    private static void ValidateCatalog(SeedSnapshot snapshot, HashSet<string> customerIds)
    {
        HashSet<string> productIds = [];
        foreach (Product product in snapshot.Products)
        {
            if (!productIds.Add(product.Id))
            {
                throw new InvalidDataException($"Product id '{product.Id}' appears more than once.");
            }

            if (product.Units.Select(unit => unit.Uom).Distinct().Count() != product.Units.Count)
            {
                throw new InvalidDataException($"Product '{product.Id}' lists a unit more than once.");
            }

            if (!product.Units.Any(unit => unit.Uom == product.BaseUom && unit.Factor == 1))
            {
                throw new InvalidDataException($"Product '{product.Id}' has no base unit '{product.BaseUom}' with factor 1.");
            }
        }

        foreach (string sku in EntryDoorModel.BomCatalog.Where(sku => !productIds.Contains(sku)))
        {
            throw new InvalidDataException($"The entry door bill of materials can emit '{sku}', which is not in the catalog.");
        }

        HashSet<(string CustomerId, string ProductId)> priced = [];
        foreach (ContractPrice price in snapshot.Prices)
        {
            if (!productIds.Contains(price.ProductId))
            {
                throw new InvalidDataException($"Price references unknown product '{price.ProductId}'.");
            }

            if (!customerIds.Contains(price.CustomerId))
            {
                throw new InvalidDataException($"Price references unknown customer '{price.CustomerId}'.");
            }

            ValidateBreaks(price);
            priced.Add((price.CustomerId, price.ProductId));
        }

        foreach (string productId in productIds)
        {
            foreach (string customerId in customerIds)
            {
                if (!priced.Contains((customerId, productId)))
                {
                    throw new InvalidDataException($"Product '{productId}' has no price for customer '{customerId}'.");
                }
            }
        }

        HashSet<string> warehouseIds = snapshot.Warehouses.Select(warehouse => warehouse.Id).ToHashSet();
        foreach (StockLevel level in snapshot.Inventory)
        {
            if (!productIds.Contains(level.ProductId))
            {
                throw new InvalidDataException($"Inventory references unknown product '{level.ProductId}'.");
            }

            if (!warehouseIds.Contains(level.WarehouseId))
            {
                throw new InvalidDataException($"Inventory references unknown warehouse '{level.WarehouseId}'.");
            }
        }
    }

    private static void ValidateBreaks(ContractPrice price)
    {
        if (price.ContractUnitPrice <= 0m || price.ContractUnitPrice > price.ListPrice)
        {
            throw new InvalidDataException($"Price of '{price.ProductId}' for '{price.CustomerId}' must be positive and at most the list price.");
        }

        int previousMinQty = 1;
        foreach (PriceBreak priceBreak in price.Breaks)
        {
            if (priceBreak.MinQty <= previousMinQty)
            {
                throw new InvalidDataException($"Price breaks of '{price.ProductId}' for '{price.CustomerId}' must start above quantity 1 and ascend.");
            }

            if (priceBreak.UnitPrice <= 0m || priceBreak.UnitPrice >= price.ContractUnitPrice)
            {
                throw new InvalidDataException($"Price break at {priceBreak.MinQty} of '{price.ProductId}' for '{price.CustomerId}' must be positive and below the contract price.");
            }

            previousMinQty = priceBreak.MinQty;
        }
    }
}
