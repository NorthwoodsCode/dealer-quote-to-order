namespace DealerQuoteToOrder.Api.Data.Entities;

/// <summary>One EDI document the Api received or sent, with the raw text and the parsed forms stored beside it.</summary>
public sealed class EdiDocumentEntity
{
    /// <summary>Wire value of <see cref="Direction"/> for a document received from a partner.</summary>
    public const string Inbound = "inbound";

    /// <summary>Wire value of <see cref="Direction"/> for a document sent to a partner.</summary>
    public const string Outbound = "outbound";

    /// <summary>Database identity; newer documents have larger ids.</summary>
    public int Id { get; init; }

    /// <summary>The trading partner.</summary>
    public required string PartnerId { get; init; }

    /// <summary><see cref="Inbound"/> or <see cref="Outbound"/>.</summary>
    public required string Direction { get; init; }

    /// <summary>Transaction set: <c>850</c>, <c>997</c>, <c>855</c>, <c>856</c>, <c>810</c> or <c>unknown</c>.</summary>
    public required string Type { get; init; }

    /// <summary>Received, Rejected, Duplicate, Held, Failed or Ordered for an 850; Sent for an outbound document.</summary>
    public required string Status { get; set; }

    /// <summary>The inbox file name, or the outbox file name of an outbound document.</summary>
    public required string FileName { get; init; }

    /// <summary>When the document was received or written.</summary>
    public required DateTimeOffset At { get; init; }

    /// <summary>ISA13.</summary>
    public string? InterchangeControlNumber { get; init; }

    /// <summary>GS06.</summary>
    public string? GroupControlNumber { get; init; }

    /// <summary>ST02.</summary>
    public string? TransactionControlNumber { get; init; }

    /// <summary>The purchase order number the document is about.</summary>
    public string? PoNumber { get; set; }

    /// <summary>The order the document produced or belongs to.</summary>
    public int? OrderId { get; set; }

    /// <summary>For an acknowledgment, ship notice or invoice, the 850 it belongs to.</summary>
    public int? RelatedDocumentId { get; init; }

    /// <summary>One line for the list.</summary>
    public string? Summary { get; set; }

    /// <summary>True when a line was priced differently from the contract.</summary>
    public bool HasVariance { get; set; }

    /// <summary>The document text as received or written.</summary>
    public required string Raw { get; init; }

    /// <summary>JSON of the segments read from an inbound document; null for an outbound one.</summary>
    public string? SegmentsJson { get; init; }

    /// <summary>JSON of the envelope validation.</summary>
    public string? EnvelopeJson { get; init; }

    /// <summary>JSON of the parsed purchase order.</summary>
    public string? DocumentJson { get; init; }

    /// <summary>JSON of the mapping.</summary>
    public string? MappingJson { get; set; }

    /// <summary>JSON array of the reasons an inbound document ended <c>Failed</c>.</summary>
    public string? ErrorsJson { get; set; }

    /// <summary>W3C trace id of the processing run.</summary>
    public string? TraceId { get; init; }
}
