using System.Text.Json;
using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Edi.Playground;
using DealerQuoteToOrder.Edi.Reconciliation;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Edi;

/// <summary>
/// Reads every inbound 850 that produced an order, with the mapping stored beside it and the order's lines, and presents
/// <see cref="LineReconciler"/>'s comparison in the shape of the storefront contract. Nothing is stored: the acknowledged price is
/// in the mapping JSON, the invoiced price is the order line's price (what the 810 carries), and an order without an invoice is pending.
/// </summary>
public sealed class ReconciliationReader(AppDbContext db)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Reads the rows and the partner totals, newest document first.</summary>
    /// <param name="partnerId">Only this partner; null for every partner.</param>
    /// <param name="documentId">Only this inbound 850; null for every document.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    public async Task<EdiReconciliationResponse> ReadAsync(string? partnerId, int? documentId, CancellationToken cancellationToken)
    {
        IQueryable<EdiDocumentEntity> query = db.EdiDocuments.AsNoTracking().Where(document =>
            document.Direction == EdiDocumentEntity.Inbound
            && document.Type == EdiDocumentTypes.PurchaseOrder
            && document.Status == EdiDocumentStatuses.Ordered
            && document.OrderId != null
            && document.MappingJson != null);
        if (partnerId is not null)
        {
            query = query.Where(document => document.PartnerId == partnerId);
        }

        if (documentId is { } id)
        {
            query = query.Where(document => document.Id == id);
        }

        List<EdiDocumentEntity> documents = await query.OrderByDescending(document => document.Id).ToListAsync(cancellationToken);
        int[] orderIds = [.. documents.Select(document => document.OrderId!.Value).Distinct()];
        Dictionary<int, OrderEntity> orders = await db.Orders.AsNoTracking()
            .Include(order => order.Lines)
            .Where(order => orderIds.Contains(order.Id))
            .ToDictionaryAsync(order => order.Id, cancellationToken);

        List<EdiReconciliationRowResponse> rows = [];
        SortedDictionary<(string PartnerId, string Currency), List<ReconciledLine>> byPartner = [];
        foreach (EdiDocumentEntity document in documents)
        {
            EdiMapping? mapping = JsonSerializer.Deserialize<EdiMapping>(document.MappingJson!, Json);
            if (mapping is null || !orders.TryGetValue(document.OrderId!.Value, out OrderEntity? order))
            {
                continue;
            }

            IReadOnlyList<ReconciledLine> reconciled = LineReconciler.Reconcile(
                [.. mapping.Lines.Select(line => new AcknowledgedLine(line.PoLineNumber, line.ProductId, line.Uom, line.Qty, line.UnitPrice))],
                [.. order.Lines.Select(line => new ConfirmedLine(line.ProductId, line.Uom, line.Qty, line.UnitPrice))],
                order.InvoicedAt is not null);
            rows.AddRange(mapping.Lines.Zip(reconciled, (line, result) => Row(document, order, line, result)));
            if (!byPartner.TryGetValue((document.PartnerId, order.Currency), out List<ReconciledLine>? lines))
            {
                lines = [];
                byPartner[(document.PartnerId, order.Currency)] = lines;
            }

            lines.AddRange(reconciled);
        }

        List<EdiReconciliationPartnerResponse> partners = [.. byPartner.Select(pair => Partner(pair.Key.PartnerId, pair.Key.Currency, ReconciliationTotals.Of(pair.Value)))];
        return new EdiReconciliationResponse(partners, rows);
    }

    private static EdiReconciliationRowResponse Row(EdiDocumentEntity document, OrderEntity order, EdiMappedLine line, ReconciledLine result) => new(
        document.Id,
        document.PartnerId,
        order.PoNumber,
        document.At,
        order.WebOrderNumber,
        order.Status.ToString(),
        order.Currency,
        order.InvoicedAt is null ? null : order.InvoiceNumber,
        line.PoLineNumber,
        line.BuyerPartNumber,
        line.ProductId,
        line.Uom,
        line.Qty,
        line.PoUnitPrice,
        line.UnitPrice,
        result.OrderUnitPrice,
        result.InvoicedUnitPrice,
        line.Status,
        result.Comparison.ToWire(),
        result.Delta);

    private static EdiReconciliationPartnerResponse Partner(string partnerId, string currency, ReconciliationTotals totals) => new(
        partnerId,
        currency,
        totals.Compared,
        totals.Differing,
        totals.Pending,
        totals.Ambiguous,
        totals.Unmatched,
        totals.Net,
        totals.Absolute);
}
