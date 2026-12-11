using System.Globalization;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Domain.Orders;
using DealerQuoteToOrder.Domain.Seed;

namespace DealerQuoteToOrder.Api.Data;

/// <summary>
/// The one historical order every reset restores for Hometown Lumber, so "the last order" exists right after a reset.
/// Its identity is the explicit negative id <see cref="OrderId"/>, which leaves SQLite's autoincrement untouched:
/// the first live order is still <c>W-000001</c>. The ERP mock has no record of it; it is history.
/// </summary>
public static class SeedHistoryOrder
{
    /// <summary>The explicit negative identity of the history order.</summary>
    public const int OrderId = -1;

    /// <summary>The web order number of the history order.</summary>
    public const string WebOrderNumber = "W-000990";

    private const string CustomerId = "HOMETOWN";
    private static readonly DateTimeOffset SubmittedAt = new(2026, 11, 24, 14, 5, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset ShippedAt = new(2026, 11, 26, 15, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset InvoicedAt = new(2026, 11, 27, 9, 0, 0, TimeSpan.Zero);

    private static readonly (string ProductId, int Qty)[] Lines =
    [
        ("TRIMBD-1X4-WH", 10),
        ("SEALANT-CLR", 6),
        ("CASING-2-PINE", 4),
    ];

    /// <summary>Builds the history order with its lines, priced at the Hometown contract prices of the seed, and its four timeline events.</summary>
    /// <param name="seed">The seed the lines and prices come from.</param>
    public static OrderEntity Build(SeedSnapshot seed)
    {
        ArgumentNullException.ThrowIfNull(seed);
        OrderEntity order = new()
        {
            Id = OrderId,
            WebOrderNumber = WebOrderNumber,
            CustomerId = CustomerId,
            ShipToId = "HOMETOWN-YARD",
            PoNumber = "HL-2026-1147",
            JobName = "Maple Street remodel",
            Source = OrderSource.Web,
            Status = OrderStatus.Invoiced,
            Currency = "USD",
            IdempotencyKey = "seed-history-hometown-1",
            UserEmail = "buyer@hometown.demo",
            SubmittedAt = SubmittedAt,
            ErpBatchNumber = "B000990",
            ErpOrderNumber = "CO000990",
            ShippedAt = ShippedAt,
            Carrier = "DMFL",
            CarrierName = "Demo Freight Lines",
            BillOfLading = "BOL000990",
            PackCount = 1,
            InvoiceNumber = "IN000990",
            InvoicedAt = InvoicedAt,
        };

        int number = 0;
        foreach ((string productId, int qty) in Lines)
        {
            number++;
            decimal unitPrice = seed.Prices.Single(price => price.CustomerId == CustomerId && price.ProductId == productId).ContractUnitPrice;
            order.Lines.Add(new OrderLineEntity
            {
                OrderId = OrderId,
                LineNumber = number,
                ProductId = productId,
                ProductName = seed.Products.Single(product => product.Id == productId).Name,
                Uom = "EA",
                Qty = qty,
                UnitPrice = unitPrice,
                ExtendedPrice = unitPrice * qty,
                ErpLineNumber = number.ToString("D3", CultureInfo.InvariantCulture),
            });
        }

        order.InvoiceAmount = order.Lines.Sum(line => line.ExtendedPrice);
        order.Events.Add(Event(SubmittedAt, "Queued", "Order accepted"));
        order.Events.Add(Event(SubmittedAt.AddMinutes(1), "Submitted", $"ERP order {order.ErpOrderNumber} confirmed"));
        order.Events.Add(Event(ShippedAt, "Shipped", $"Shipped by {order.Carrier}, BOL {order.BillOfLading}, 1 packs"));
        order.Events.Add(Event(InvoicedAt, "Invoiced", string.Create(CultureInfo.InvariantCulture, $"Invoice {order.InvoiceNumber} {order.InvoiceAmount:0.00} USD")));
        return order;
    }

    private static OrderEventEntity Event(DateTimeOffset at, string step, string message) =>
        new() { OrderId = OrderId, At = at, Step = step, Message = message };
}
