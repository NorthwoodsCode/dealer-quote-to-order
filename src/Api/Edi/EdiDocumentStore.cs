using System.Globalization;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Api.Edi;

/// <summary>Writes outbound documents: one row per document, and, after the caller's transaction commits, one file in the partner's outbox folder.</summary>
public sealed class EdiDocumentStore(AppDbContext db, EdiOptions options)
{
    /// <summary>Adds the row of an outbound document and saves it; the file follows with <see cref="WriteOutboxFileAsync"/>.</summary>
    public async Task<EdiDocumentEntity> AddOutboundAsync(OutboundDocument document, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        string transaction = document.Numbers.TransactionText;
        EdiDocumentEntity entity = new()
        {
            PartnerId = document.PartnerId,
            Direction = EdiDocumentEntity.Outbound,
            Type = document.Type,
            Status = EdiDocumentStatuses.Sent,
            FileName = $"{document.At.UtcDateTime.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture)}-{document.Type}-{transaction}.edi",
            At = document.At,
            InterchangeControlNumber = document.Numbers.InterchangeText,
            GroupControlNumber = document.Numbers.GroupText,
            TransactionControlNumber = transaction,
            PoNumber = document.PoNumber,
            OrderId = document.OrderId,
            RelatedDocumentId = document.RelatedDocumentId,
            Summary = document.Summary,
            HasVariance = document.HasVariance,
            Raw = document.Text,
            TraceId = document.TraceId,
        };
        db.EdiDocuments.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return entity;
    }

    /// <summary>Writes the document's text to the partner's outbox folder under the name stored on its row.</summary>
    public async Task WriteOutboxFileAsync(EdiDocumentEntity document, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        string folder = options.OutboxFolder(document.PartnerId);
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, document.FileName), document.Raw, cancellationToken);
    }

    /// <summary>Writes the document's outbox file when it is not there, for a repeated event whose first file write failed.</summary>
    /// <param name="document">A stored outbound document.</param>
    /// <param name="cancellationToken">Stops the write.</param>
    public async Task WriteOutboxFileIfMissingAsync(EdiDocumentEntity document, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!File.Exists(Path.Combine(options.OutboxFolder(document.PartnerId), document.FileName)))
        {
            await WriteOutboxFileAsync(document, cancellationToken);
        }
    }

    /// <summary>Describes an outbound document to store.</summary>
    /// <param name="PartnerId">The partner it goes to.</param>
    /// <param name="Type">Transaction set.</param>
    /// <param name="Text">The document text.</param>
    /// <param name="Numbers">The control numbers it carries.</param>
    /// <param name="At">When it was written.</param>
    /// <param name="PoNumber">The purchase order number.</param>
    /// <param name="OrderId">The order it belongs to.</param>
    /// <param name="RelatedDocumentId">The 850 it answers.</param>
    /// <param name="Summary">One line for the list.</param>
    /// <param name="HasVariance">True when the exchange had a price variance.</param>
    /// <param name="TraceId">Trace id of the run.</param>
    public sealed record OutboundDocument(
        string PartnerId,
        string Type,
        string Text,
        ControlNumbers Numbers,
        DateTimeOffset At,
        string? PoNumber,
        int? OrderId,
        int? RelatedDocumentId,
        string Summary,
        bool HasVariance,
        string? TraceId);
}
