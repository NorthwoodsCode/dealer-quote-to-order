using System.Globalization;
using DealerQuoteToOrder.Domain.Catalog;
using DealerQuoteToOrder.Domain.Inventory;

namespace DealerQuoteToOrder.MockErp.Mi;

/// <summary>Program <c>MockInventoryMI</c>: availability per warehouse from the seed stock rows.</summary>
public sealed class MockInventoryMi(MockCatalog catalog) : IMiProgram
{
    /// <inheritdoc />
    public string Name => "MockInventoryMI";

    /// <inheritdoc />
    public MiTransaction? Find(string transaction) => transaction switch
    {
        "MockGetAvailability" => GetAvailability,
        _ => null,
    };

    private MiResult GetAvailability(MiInput input)
    {
        string? itno = input.Get("ITNO");
        if (itno is null)
        {
            return MiResult.Fail("MISSING_FIELD", "Field ITNO is mandatory.", "ITNO");
        }

        string? whlo = input.Get("WHLO");
        if (whlo is not null && !catalog.Warehouses.Any(warehouse => warehouse.Id == whlo))
        {
            return MiResult.Fail("NOT_FOUND", $"Warehouse {whlo} does not exist.", "WHLO");
        }

        Product? product = catalog.FindProduct(itno);
        if (product is null)
        {
            return MiResult.Fail("UNKNOWN_ITEM", $"Item {itno} does not exist.", "ITNO");
        }

        List<IReadOnlyDictionary<string, string>> records = [];
        foreach (Warehouse warehouse in catalog.Warehouses.Where(candidate => whlo is null || candidate.Id == whlo))
        {
            StockLevel? stock = catalog.Stock.FirstOrDefault(level => level.ProductId == itno && level.WarehouseId == warehouse.Id);
            if (stock is null)
            {
                continue;
            }

            records.Add(new Dictionary<string, string>
            {
                ["WHLO"] = warehouse.Id,
                ["ITNO"] = itno,
                ["ALUN"] = product.BaseUom,
                ["MockAvailableQty"] = stock.Quantity.ToString(CultureInfo.InvariantCulture),
            });
        }

        return MiResult.Ok(records);
    }
}
