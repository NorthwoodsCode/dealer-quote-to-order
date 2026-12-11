using System.Globalization;
using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Domain.Orders;
using DealerQuoteToOrder.Edi.Documents;
using DealerQuoteToOrder.Edi.Playground;
using DealerQuoteToOrder.Edi.X12;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace DealerQuoteToOrder.Api.Edi;

/// <summary>Why an ERP event was not applied.</summary>
public enum ErpEventFailure
{
    /// <summary>The event was applied, or had been applied before.</summary>
    None,

    /// <summary>No order carries the event's ERP order number.</summary>
    NotFound,

    /// <summary>An invoice arrived for an order that has not shipped.</summary>
    NotShipped,

    /// <summary>The invoice's currency is not the order's.</summary>
    CurrencyMismatch,
}

/// <summary>The result of handling one ERP event.</summary>
/// <param name="Failure">Why the event was refused, or <see cref="ErpEventFailure.None"/>.</param>
/// <param name="Outcome">The outcome when it was not refused.</param>
public sealed record ErpEventResult(ErpEventFailure Failure, ErpEventOutcomeResponse? Outcome);

/// <summary>
/// Applies the ship and invoice events the ERP mock posts: records the shipment or invoice on the order with a timeline step, moves the
/// status, and for an EDI order writes the 856 or 810 to the partner's outbox. The same event twice is applied once. Everything of one
/// event happens in one transaction, so an event that cannot finish leaves the order as it was and the mock rolls the shipment back.
/// </summary>
public sealed class ErpEventHandler(
    AppDbContext db,
    PartnerDirectory partners,
    SsccAllocator ssccs,
    EdiControlNumberService numbers,
    EdiDocumentStore store,
    EdiDocumentReader reader,
    TimeProvider clock)
{
    private const string RemitTo = "Northwoods Demo Supply";

    /// <summary>Applies a validated event.</summary>
    public async Task<ErpEventResult> ApplyAsync(string type, string orderNo, DateTimeOffset at, ErpShipmentEvent? shipment, ErpInvoiceEvent? invoice, CancellationToken cancellationToken)
    {
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        OrderEntity? order = await db.Orders.Include(o => o.Lines).Include(o => o.Events).SingleOrDefaultAsync(o => o.ErpOrderNumber == orderNo, cancellationToken);
        if (order is null)
        {
            return new ErpEventResult(ErpEventFailure.NotFound, null);
        }

        bool shipped = type == "shipped";
        if (!shipped && order.ShippedAt is null)
        {
            return new ErpEventResult(ErpEventFailure.NotShipped, null);
        }

        string documentType = shipped ? EdiDocumentTypes.ShipNotice : EdiDocumentTypes.Invoice;
        if ((shipped ? order.ShippedAt : order.InvoicedAt) is not null)
        {
            List<EdiDocumentEntity> existing = await db.EdiDocuments.AsNoTracking()
                .Where(d => d.OrderId == order.Id && d.Direction == EdiDocumentEntity.Outbound && d.Type == documentType)
                .OrderBy(d => d.Id)
                .ToListAsync(cancellationToken);
            foreach (EdiDocumentEntity document in existing)
            {
                await store.WriteOutboxFileIfMissingAsync(document, cancellationToken);
            }

            return new ErpEventResult(ErpEventFailure.None, Outcome(orderNo, order, type, applied: false, await reader.SummariesAsync(existing, cancellationToken)));
        }

        if (!shipped && !string.Equals(invoice!.Currency, order.Currency, StringComparison.OrdinalIgnoreCase))
        {
            return new ErpEventResult(ErpEventFailure.CurrencyMismatch, null);
        }

        EdiDocumentEntity? written = shipped
            ? await ApplyShippedAsync(order, at, shipment!, cancellationToken)
            : await ApplyInvoicedAsync(order, at, invoice!, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        if (written is not null)
        {
            await store.WriteOutboxFileAsync(written, cancellationToken);
        }

        List<EdiDocumentSummaryResponse> documents = written is null ? [] : await reader.SummariesAsync([written], cancellationToken);
        return new ErpEventResult(ErpEventFailure.None, Outcome(orderNo, order, type, applied: true, documents));
    }

    private static ErpEventOutcomeResponse Outcome(string orderNo, OrderEntity order, string type, bool applied, IReadOnlyList<EdiDocumentSummaryResponse> documents) =>
        new(orderNo, order.WebOrderNumber, type, applied, order.Status.ToString(), documents);

    private async Task<EdiDocumentEntity?> ApplyShippedAsync(OrderEntity order, DateTimeOffset at, ErpShipmentEvent shipment, CancellationToken cancellationToken)
    {
        int packs = shipment.PackCount!.Value;
        order.ShippedAt = at;
        order.Carrier = shipment.Carrier;
        order.CarrierName = shipment.CarrierName;
        order.BillOfLading = shipment.BillOfLading;
        order.PackCount = packs;
        order.Status = OrderStatus.Shipped;
        order.Events.Add(Step(at, "Shipped", $"Shipped by {shipment.Carrier}, BOL {shipment.BillOfLading}, {packs.ToString(CultureInfo.InvariantCulture)} packs"));

        PartnerRuntime? partner = order.PartnerId is null ? null : partners.Find(order.PartnerId);
        if (partner is null)
        {
            return null;
        }

        IReadOnlyList<string> labels = await ssccs.AllocateAsync(partner.Profile, packs, cancellationToken);
        order.SsccsJson = JsonColumns.Write(labels);
        EdiDocumentEntity inbound = await InboundOrderAsync(order, cancellationToken);
        ControlNumbers control = await numbers.AllocateAsync(partner.Profile.Id, cancellationToken);
        decimal averageWeight = shipment.PackWeightsLbs!.Sum() / shipment.PackWeightsLbs!.Count;
        ShipmentNotice notice = new(
            "S" + order.WebOrderNumber[2..],
            order.PoNumber,
            order.WebOrderNumber,
            shipment.Carrier!,
            shipment.BillOfLading!,
            at,
            averageWeight,
            labels,
            [.. order.Lines.OrderBy(line => line.LineNumber).Select(line => new ShipmentLine(BuyerPart(partner, line.ProductId), line.ProductId, line.Qty, line.Uom))]);
        string text = ShipNotice856Writer.Write(notice, partner.Profile, control, clock.GetUtcNow());
        return await store.AddOutboundAsync(
            new EdiDocumentStore.OutboundDocument(
                partner.Profile.Id,
                EdiDocumentTypes.ShipNotice,
                text,
                control,
                clock.GetUtcNow(),
                order.PoNumber,
                order.Id,
                inbound.Id,
                $"Shipment {notice.ShipmentId}, {packs.ToString(CultureInfo.InvariantCulture)} packs",
                false,
                System.Diagnostics.Activity.Current?.TraceId.ToString()),
            cancellationToken);
    }

    private async Task<EdiDocumentEntity?> ApplyInvoicedAsync(OrderEntity order, DateTimeOffset at, ErpInvoiceEvent invoice, CancellationToken cancellationToken)
    {
        decimal amount = invoice.Amount!.Value;
        order.InvoicedAt = at;
        order.InvoiceNumber = invoice.InvoiceNumber;
        order.InvoiceAmount = amount;
        order.Status = OrderStatus.Invoiced;
        order.Events.Add(Step(at, "Invoiced", $"Invoice {invoice.InvoiceNumber} {amount.ToString("0.00", CultureInfo.InvariantCulture)} {invoice.Currency}"));

        PartnerRuntime? partner = order.PartnerId is null ? null : partners.Find(order.PartnerId);
        if (partner is null)
        {
            return null;
        }

        EdiDocumentEntity inbound = await InboundOrderAsync(order, cancellationToken);
        EdiPurchaseOrder? parsed = inbound.DocumentJson is null ? null : JsonColumns.Read<EdiPurchaseOrder>(inbound.DocumentJson);
        ShipToEntity shipTo = await db.ShipTos.AsNoTracking().SingleAsync(candidate => candidate.Id == order.ShipToId, cancellationToken);
        string customerName = await db.Customers.AsNoTracking().Where(customer => customer.Id == order.CustomerId).Select(customer => customer.Name).SingleAsync(cancellationToken);
        ControlNumbers control = await numbers.AllocateAsync(partner.Profile.Id, cancellationToken);
        DateTimeOffset now = clock.GetUtcNow();
        InvoiceDocument document = new(
            invoice.InvoiceNumber!,
            at,
            order.PoNumber,
            parsed?.PoDate ?? order.SubmittedAt.UtcDateTime.ToString("yyyyMMdd", CultureInfo.InvariantCulture),
            order.WebOrderNumber,
            parsed?.ShipToLocationCode ?? shipTo.PartnerLocationCode ?? order.ShipToId,
            shipTo.Name,
            order.CustomerId,
            customerName,
            RemitTo,
            order.ShippedAt!.Value,
            amount,
            [.. order.Lines.OrderBy(line => line.LineNumber).Select(line => new InvoiceLine(BuyerPart(partner, line.ProductId), line.ProductId, line.Qty, line.Uom, line.UnitPrice))]);
        string text = Invoice810Writer.Write(document, partner.Profile, control, now);
        return await store.AddOutboundAsync(
            new EdiDocumentStore.OutboundDocument(
                partner.Profile.Id,
                EdiDocumentTypes.Invoice,
                text,
                control,
                now,
                order.PoNumber,
                order.Id,
                inbound.Id,
                $"Invoice {invoice.InvoiceNumber}, {amount.ToString("0.00", CultureInfo.InvariantCulture)}",
                false,
                System.Diagnostics.Activity.Current?.TraceId.ToString()),
            cancellationToken);
    }

    private Task<EdiDocumentEntity> InboundOrderAsync(OrderEntity order, CancellationToken cancellationToken) =>
        db.EdiDocuments.AsNoTracking().SingleAsync(
            document => document.OrderId == order.Id && document.Direction == EdiDocumentEntity.Inbound && document.Type == EdiDocumentTypes.PurchaseOrder,
            cancellationToken);

    private static string BuyerPart(PartnerRuntime partner, string productId) =>
        partner.Items.Entries.FirstOrDefault(entry => entry.ProductId == productId)?.BuyerPartNumber ?? productId;

    private static OrderEventEntity Step(DateTimeOffset at, string step, string message) =>
        new() { At = at, Step = step, Message = message, TraceId = System.Diagnostics.Activity.Current?.TraceId.ToString() };
}
