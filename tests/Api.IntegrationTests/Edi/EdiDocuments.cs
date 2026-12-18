namespace DealerQuoteToOrder.Api.IntegrationTests.Edi;

/// <summary>Wire shape of <c>EdiPartner</c>.</summary>
public sealed record EdiPartnerDocument(
    string Id,
    string Name,
    string CustomerId,
    string Version,
    string InterchangeQualifier,
    string InterchangeId,
    decimal PriceTolerancePercent,
    string PriceVarianceAction,
    string Gs1CompanyPrefix);

/// <summary>Wire shape of <c>EdiFixture</c>.</summary>
public sealed record EdiFixtureDocument(string Name, string PartnerId, string Scenario, string Title, string Content);

/// <summary>Wire shape of <c>EdiSegment</c>.</summary>
public sealed record EdiSegmentDocument(int Position, string Id, List<string> Elements);

/// <summary>Wire shape of <c>EdiValidationError</c>.</summary>
public sealed record EdiValidationErrorDocument(string Code, string Message, string? SegmentId, int? SegmentPosition);

/// <summary>Wire shape of <c>EdiEnvelopeValidation</c>.</summary>
public sealed record EdiEnvelopeDocument(
    string Status,
    string? InterchangeControlNumber,
    string? GroupControlNumber,
    string? TransactionControlNumber,
    string? SenderId,
    string? ReceiverId,
    List<EdiValidationErrorDocument> Errors);

/// <summary>Wire shape of <c>EdiPurchaseOrder</c>, the members the tests read.</summary>
public sealed record EdiPurchaseOrderDocument(string PoNumber, string PoDate, string? ShipToLocationCode, List<EdiPurchaseOrderLineDocument> Lines);

/// <summary>Wire shape of <c>EdiPurchaseOrderLine</c>, the members the tests read.</summary>
public sealed record EdiPurchaseOrderLineDocument(string LineNumber, decimal Qty, string Uom, decimal UnitPrice);

/// <summary>Wire shape of <c>EdiMappedLine</c>.</summary>
public sealed record EdiMappedLineDocument(
    string PoLineNumber,
    string BuyerPartNumber,
    string? ProductId,
    string? ProductName,
    string? Uom,
    int Qty,
    decimal PoUnitPrice,
    decimal? ContractUnitPrice,
    decimal? UnitPrice,
    string Status,
    string? Reason,
    decimal? VariancePercent,
    decimal? DollarImpact,
    bool? WithinTolerance);

/// <summary>Wire shape of <c>EdiMapping</c>.</summary>
public sealed record EdiMappingDocument(string CustomerId, string? ShipToId, string? ShipToError, string? RequestedDeliveryDate, List<EdiMappedLineDocument> Lines, bool Hold, string AcknowledgmentType);

/// <summary>Wire shape of <c>EdiPlaygroundResult</c>.</summary>
public sealed record EdiPlaygroundDocument(
    string PartnerId,
    List<EdiSegmentDocument> Segments,
    EdiEnvelopeDocument Envelope,
    EdiPurchaseOrderDocument? Document,
    EdiMappingDocument? Mapping,
    string? Ack997,
    string? Ack855);

/// <summary>Wire shape of <c>EdiDocumentSummary</c>.</summary>
public sealed record EdiDocumentSummaryDocument(
    int Id,
    string PartnerId,
    string Direction,
    string Type,
    string Status,
    string FileName,
    DateTimeOffset At,
    bool HasVariance,
    string? InterchangeControlNumber,
    string? TransactionControlNumber,
    string? PoNumber,
    string? WebOrderNumber,
    int? RelatedDocumentId,
    string? Summary);

/// <summary>Wire shape of <c>EdiDocumentDetail</c>.</summary>
public sealed record EdiDocumentDetailDocument(
    int Id,
    string PartnerId,
    string Direction,
    string Type,
    string Status,
    string FileName,
    DateTimeOffset At,
    bool HasVariance,
    string? InterchangeControlNumber,
    string? TransactionControlNumber,
    string? PoNumber,
    string? WebOrderNumber,
    int? RelatedDocumentId,
    string? Summary,
    string Raw,
    List<EdiSegmentDocument> Segments,
    List<EdiDocumentSummaryDocument> Related,
    EdiEnvelopeDocument? Envelope,
    EdiPurchaseOrderDocument? Document,
    EdiMappingDocument? Mapping,
    List<string>? Errors);

/// <summary>Wire shape of <c>EdiVarianceRow</c>.</summary>
public sealed record EdiVarianceRowDocument(
    string PartnerId,
    string PoNumber,
    string? WebOrderNumber,
    DateTimeOffset ReceivedAt,
    string LineNumber,
    string BuyerPartNumber,
    string ProductId,
    int Qty,
    string Uom,
    decimal PoUnitPrice,
    decimal ContractUnitPrice,
    decimal VariancePercent,
    decimal DollarImpact,
    string Action,
    bool WithinTolerance,
    decimal PartnerRunningImpact,
    decimal PartnerTotalImpact);

/// <summary>Wire shape of <c>EdiInboxDropped</c>.</summary>
public sealed record EdiInboxDroppedDocument(string PartnerId, string FileName);

/// <summary>Wire shape of <c>ErpEventOutcome</c>.</summary>
public sealed record ErpEventOutcomeDocument(string OrderNo, string WebOrderNumber, string Type, bool Applied, string Status, List<EdiDocumentSummaryDocument> Documents);

/// <summary>Wire shape of <c>ShipOrderOutcome</c>.</summary>
public sealed record ShipOrderOutcomeDocument(
    string OrderNo,
    string WebOrderNumber,
    DateTimeOffset ShippedAt,
    string Carrier,
    string BillOfLading,
    int PackCount,
    string InvoiceNumber,
    decimal InvoiceAmount,
    string Status,
    List<EdiDocumentSummaryDocument> Documents);

/// <summary>Wire shape of <c>EdiReconciliationRow</c>.</summary>
public sealed record EdiReconciliationRowDocument(
    int DocumentId,
    string PartnerId,
    string PoNumber,
    DateTimeOffset ReceivedAt,
    string WebOrderNumber,
    string OrderStatus,
    string Currency,
    string? InvoiceNumber,
    string LineNumber,
    string BuyerPartNumber,
    string? ProductId,
    string? Uom,
    int Qty,
    decimal PoUnitPrice,
    decimal? AcknowledgedUnitPrice,
    decimal? OrderUnitPrice,
    decimal? InvoicedUnitPrice,
    string Status,
    string Comparison,
    decimal? Delta);

/// <summary>Wire shape of <c>EdiReconciliationPartner</c>.</summary>
public sealed record EdiReconciliationPartnerDocument(string PartnerId, string Currency, int Compared, int Differing, int Pending, int Ambiguous, int Unmatched, decimal Net, decimal Absolute);

/// <summary>Wire shape of <c>EdiReconciliation</c>.</summary>
public sealed record EdiReconciliationDocument(List<EdiReconciliationPartnerDocument> Partners, List<EdiReconciliationRowDocument> Rows);
