using System.Text.Json;
using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Edi.Playground;
using DealerQuoteToOrder.Edi.X12;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Edi;

/// <summary>Filters of the document list; every member is optional.</summary>
/// <param name="PartnerId">Only this partner.</param>
/// <param name="Direction">Only this direction.</param>
/// <param name="Type">Only this transaction set.</param>
/// <param name="Status">Only this status.</param>
/// <param name="WebOrderNumber">Only documents of this order.</param>
/// <param name="Limit">At most this many rows.</param>
public sealed record EdiDocumentFilter(string? PartnerId, string? Direction, string? Type, string? Status, string? WebOrderNumber, int Limit);

/// <summary>Reads stored documents and presents them in the shapes of the storefront contract.</summary>
public sealed class EdiDocumentReader(AppDbContext db)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Lists documents newest first.</summary>
    public async Task<List<EdiDocumentSummaryResponse>> ListAsync(EdiDocumentFilter filter, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        IQueryable<EdiDocumentEntity> query = db.EdiDocuments.AsNoTracking();
        if (filter.PartnerId is not null)
        {
            query = query.Where(document => document.PartnerId == filter.PartnerId);
        }

        if (filter.Direction is not null)
        {
            query = query.Where(document => document.Direction == filter.Direction);
        }

        if (filter.Type is not null)
        {
            query = query.Where(document => document.Type == filter.Type);
        }

        if (filter.Status is not null)
        {
            query = query.Where(document => document.Status == filter.Status);
        }

        if (filter.WebOrderNumber is not null)
        {
            string number = filter.WebOrderNumber;
            query = query.Where(document => db.Orders.Any(order => order.Id == document.OrderId && order.WebOrderNumber == number));
        }

        List<EdiDocumentEntity> rows = await query.OrderByDescending(document => document.Id).Take(filter.Limit).ToListAsync(cancellationToken);
        return await SummariesAsync(rows, cancellationToken);
    }

    /// <summary>Summaries of the given documents, in the order given.</summary>
    public async Task<List<EdiDocumentSummaryResponse>> SummariesAsync(IReadOnlyList<EdiDocumentEntity> rows, CancellationToken cancellationToken)
    {
        int[] orderIds = [.. rows.Where(row => row.OrderId is not null).Select(row => row.OrderId!.Value).Distinct()];
        Dictionary<int, string> numbers = await db.Orders.AsNoTracking()
            .Where(order => orderIds.Contains(order.Id))
            .ToDictionaryAsync(order => order.Id, order => order.WebOrderNumber, cancellationToken);
        return [.. rows.Select(row => Summary(row, row.OrderId is { } id ? numbers.GetValueOrDefault(id) : null))];
    }

    /// <summary>Reads one document with its parsed forms and the other documents of the same exchange; null when it does not exist.</summary>
    public async Task<EdiDocumentDetailResponse?> GetAsync(int id, CancellationToken cancellationToken)
    {
        EdiDocumentEntity? row = await db.EdiDocuments.AsNoTracking().SingleOrDefaultAsync(document => document.Id == id, cancellationToken);
        if (row is null)
        {
            return null;
        }

        int root = row.RelatedDocumentId ?? row.Id;
        List<EdiDocumentEntity> others = await db.EdiDocuments.AsNoTracking()
            .Where(document => document.Id != id && (document.Id == root || document.RelatedDocumentId == root))
            .OrderBy(document => document.Id)
            .ToListAsync(cancellationToken);
        EdiDocumentSummaryResponse summary = (await SummariesAsync([row], cancellationToken))[0];
        return new EdiDocumentDetailResponse(
            summary.Id,
            summary.PartnerId,
            summary.Direction,
            summary.Type,
            summary.Status,
            summary.FileName,
            summary.At,
            summary.HasVariance,
            summary.InterchangeControlNumber,
            summary.TransactionControlNumber,
            summary.PoNumber,
            summary.WebOrderNumber,
            summary.RelatedDocumentId,
            summary.Summary,
            row.Raw,
            ReadSegments(row),
            await SummariesAsync(others, cancellationToken),
            Read<EdiEnvelopeValidation>(row.EnvelopeJson),
            Read<EdiPurchaseOrder>(row.DocumentJson),
            Read<EdiMapping>(row.MappingJson),
            Read<List<string>>(row.ErrorsJson));
    }

    private static EdiDocumentSummaryResponse Summary(EdiDocumentEntity row, string? webOrderNumber) => new(
        row.Id,
        row.PartnerId,
        row.Direction,
        row.Type,
        row.Status,
        row.FileName,
        row.At,
        row.HasVariance,
        row.InterchangeControlNumber,
        row.TransactionControlNumber,
        row.PoNumber,
        webOrderNumber,
        row.RelatedDocumentId,
        row.Summary);

    private static IReadOnlyList<EdiSegment> ReadSegments(EdiDocumentEntity row)
    {
        if (row.SegmentsJson is not null)
        {
            return Read<List<EdiSegment>>(row.SegmentsJson) ?? [];
        }

        try
        {
            return [.. SegmentReader.Read(row.Raw).Select(segment => new EdiSegment(segment.Position, segment.Id, segment.Elements))];
        }
        catch (EdiFormatException)
        {
            return [];
        }
    }

    private static T? Read<T>(string? json)
        where T : class =>
        json is null ? null : JsonSerializer.Deserialize<T>(json, Json);
}
