using DealerQuoteToOrder.Edi.Playground;

namespace DealerQuoteToOrder.Api.Contracts;

/// <summary><c>EdiPartner</c> in the storefront contract.</summary>
/// <param name="Id">Partner id.</param>
/// <param name="Name">Display name.</param>
/// <param name="CustomerId">The seeded customer the partner's orders belong to.</param>
/// <param name="Version">X12 version.</param>
/// <param name="InterchangeQualifier">The partner's ISA qualifier.</param>
/// <param name="InterchangeId">The partner's ISA sender id.</param>
/// <param name="PriceTolerancePercent">Largest accepted price difference in percent.</param>
/// <param name="PriceVarianceAction">What happens beyond the tolerance.</param>
/// <param name="Gs1CompanyPrefix">The prefix SSCC-18 numbers are built from.</param>
public sealed record EdiPartnerResponse(
    string Id,
    string Name,
    string CustomerId,
    string Version,
    string InterchangeQualifier,
    string InterchangeId,
    decimal PriceTolerancePercent,
    string PriceVarianceAction,
    string Gs1CompanyPrefix);

/// <summary><c>EdiFixture</c> in the storefront contract.</summary>
/// <param name="Name">File name without extension.</param>
/// <param name="PartnerId">The partner the document comes from.</param>
/// <param name="Scenario">The scenario it shows.</param>
/// <param name="Title">What it demonstrates.</param>
/// <param name="Content">The document text.</param>
public sealed record EdiFixtureResponse(string Name, string PartnerId, string Scenario, string Title, string Content);

/// <summary><c>EdiPlaygroundRequest</c> in the storefront contract.</summary>
/// <param name="PartnerId">The partner to run the document against; required, at most 32 characters.</param>
/// <param name="Content">The X12 text; required, at most 65536 characters.</param>
public sealed record EdiPlaygroundRequest(string? PartnerId, string? Content);

/// <summary><c>EdiDocumentSummary</c> in the storefront contract.</summary>
/// <param name="Id">Document id.</param>
/// <param name="PartnerId">Partner id.</param>
/// <param name="Direction"><c>inbound</c> or <c>outbound</c>.</param>
/// <param name="Type">Transaction set.</param>
/// <param name="Status">Document status.</param>
/// <param name="FileName">File name.</param>
/// <param name="At">When received or written.</param>
/// <param name="HasVariance">True when a line was priced differently from the contract.</param>
/// <param name="InterchangeControlNumber">ISA13.</param>
/// <param name="TransactionControlNumber">ST02.</param>
/// <param name="PoNumber">The purchase order number.</param>
/// <param name="WebOrderNumber">The order the document belongs to.</param>
/// <param name="RelatedDocumentId">The 850 an acknowledgment, ship notice or invoice answers.</param>
/// <param name="Summary">One line for the list.</param>
public sealed record EdiDocumentSummaryResponse(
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

/// <summary><c>EdiDocumentDetail</c> in the storefront contract.</summary>
/// <param name="Id">Document id.</param>
/// <param name="PartnerId">Partner id.</param>
/// <param name="Direction"><c>inbound</c> or <c>outbound</c>.</param>
/// <param name="Type">Transaction set.</param>
/// <param name="Status">Document status.</param>
/// <param name="FileName">File name.</param>
/// <param name="At">When received or written.</param>
/// <param name="HasVariance">True when a line was priced differently from the contract.</param>
/// <param name="InterchangeControlNumber">ISA13.</param>
/// <param name="TransactionControlNumber">ST02.</param>
/// <param name="PoNumber">The purchase order number.</param>
/// <param name="WebOrderNumber">The order the document belongs to.</param>
/// <param name="RelatedDocumentId">The 850 an acknowledgment, ship notice or invoice answers.</param>
/// <param name="Summary">One line for the list.</param>
/// <param name="Raw">The document text.</param>
/// <param name="Segments">The segments read from the text.</param>
/// <param name="Related">The other documents of the same exchange.</param>
/// <param name="Envelope">The envelope validation, for an inbound document.</param>
/// <param name="Document">The parsed purchase order.</param>
/// <param name="Mapping">The mapping.</param>
/// <param name="Errors">Why the document ended <c>Failed</c>.</param>
public sealed record EdiDocumentDetailResponse(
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
    IReadOnlyList<EdiSegment> Segments,
    IReadOnlyList<EdiDocumentSummaryResponse> Related,
    EdiEnvelopeValidation? Envelope,
    EdiPurchaseOrder? Document,
    EdiMapping? Mapping,
    IReadOnlyList<string>? Errors);

/// <summary><c>EdiVarianceRow</c> in the storefront contract; the property names are the column names of <c>reports/edi_price_variance.sql</c>.</summary>
public sealed class EdiVarianceRowResponse
{
    /// <summary>Partner id.</summary>
    public string PartnerId { get; init; } = string.Empty;

    /// <summary>The purchase order number.</summary>
    public string PoNumber { get; init; } = string.Empty;

    /// <summary>The order the 850 produced, when it did.</summary>
    public string? WebOrderNumber { get; init; }

    /// <summary>When the 850 was received.</summary>
    public DateTimeOffset ReceivedAt { get; init; }

    /// <summary>The PO line number.</summary>
    public string LineNumber { get; init; } = string.Empty;

    /// <summary>The buyer's part number.</summary>
    public string BuyerPartNumber { get; init; } = string.Empty;

    /// <summary>Our product id.</summary>
    public string ProductId { get; init; } = string.Empty;

    /// <summary>Quantity.</summary>
    public int Qty { get; init; }

    /// <summary>Unit of measure.</summary>
    public string Uom { get; init; } = string.Empty;

    /// <summary>The price on the PO.</summary>
    public decimal PoUnitPrice { get; init; }

    /// <summary>The contract price.</summary>
    public decimal ContractUnitPrice { get; init; }

    /// <summary>Difference in percent.</summary>
    public decimal VariancePercent { get; init; }

    /// <summary>(PO price - contract price) x quantity, signed.</summary>
    public decimal DollarImpact { get; init; }

    /// <summary>What happened to the line.</summary>
    public string Action { get; init; } = string.Empty;

    /// <summary>True when the difference was inside the tolerance.</summary>
    public bool WithinTolerance { get; init; }

    /// <summary>Running sum of the dollar impact per partner.</summary>
    public decimal PartnerRunningImpact { get; init; }

    /// <summary>Total dollar impact per partner.</summary>
    public decimal PartnerTotalImpact { get; init; }
}

/// <summary><c>EdiInboxDrop</c> in the storefront contract: exactly one of <paramref name="Fixture"/> or <paramref name="Content"/>.</summary>
/// <param name="Fixture">A fixture name.</param>
/// <param name="Content">Raw X12 text, at most 65536 characters.</param>
/// <param name="FileName">Optional file name, letters, digits, dot, underscore and hyphen.</param>
public sealed record EdiInboxDropRequest(string? Fixture, string? Content, string? FileName);

/// <summary><c>EdiInboxDropped</c> in the storefront contract.</summary>
/// <param name="PartnerId">The partner whose inbox received the file.</param>
/// <param name="FileName">The file name written.</param>
public sealed record EdiInboxDroppedResponse(string PartnerId, string FileName);

/// <summary><c>ShipOrderRequest</c> in the storefront contract.</summary>
/// <param name="Carrier">Carrier code, 2 to 4 characters.</param>
/// <param name="BillOfLading">Bill of lading, at most 30 characters.</param>
/// <param name="PackCount">Number of packs, 1 to 999.</param>
public sealed record ShipOrderRequest(string? Carrier, string? BillOfLading, int? PackCount);

/// <summary><c>ShipOrderOutcome</c> in the storefront contract.</summary>
/// <param name="OrderNo">The ERP order number.</param>
/// <param name="WebOrderNumber">The storefront order number.</param>
/// <param name="ShippedAt">When the ERP shipped it.</param>
/// <param name="Carrier">Carrier code.</param>
/// <param name="BillOfLading">Bill of lading.</param>
/// <param name="PackCount">Number of packs.</param>
/// <param name="InvoiceNumber">Invoice number.</param>
/// <param name="InvoiceAmount">Invoice amount.</param>
/// <param name="Status">The order status after the events.</param>
/// <param name="Documents">The 856 and 810 for an EDI order.</param>
public sealed record ShipOrderOutcomeResponse(
    string OrderNo,
    string WebOrderNumber,
    DateTimeOffset ShippedAt,
    string Carrier,
    string BillOfLading,
    int PackCount,
    string InvoiceNumber,
    decimal InvoiceAmount,
    string Status,
    IReadOnlyList<EdiDocumentSummaryResponse> Documents);

/// <summary><c>ErpShipmentEvent</c> in the storefront contract.</summary>
/// <param name="Carrier">Carrier code, 2 to 4 characters.</param>
/// <param name="CarrierName">Carrier name, at most 60 characters.</param>
/// <param name="BillOfLading">Bill of lading, 1 to 30 characters.</param>
/// <param name="PackCount">Number of packs, 1 to 999.</param>
/// <param name="PackWeightsLbs">One weight per pack.</param>
public sealed record ErpShipmentEvent(string? Carrier, string? CarrierName, string? BillOfLading, int? PackCount, IReadOnlyList<decimal>? PackWeightsLbs);

/// <summary><c>ErpInvoiceEvent</c> in the storefront contract.</summary>
/// <param name="InvoiceNumber">Invoice number, 1 to 20 characters.</param>
/// <param name="Amount">Invoice amount, not negative.</param>
/// <param name="Currency">ISO currency code.</param>
public sealed record ErpInvoiceEvent(string? InvoiceNumber, decimal? Amount, string? Currency);

/// <summary><c>ErpEvent</c> in the storefront contract.</summary>
/// <param name="Type"><c>shipped</c> or <c>invoiced</c>.</param>
/// <param name="OrderNo">The ERP order number.</param>
/// <param name="At">When the event happened.</param>
/// <param name="Shipment">Required with <c>shipped</c>.</param>
/// <param name="Invoice">Required with <c>invoiced</c>.</param>
public sealed record ErpEventRequest(string? Type, string? OrderNo, DateTimeOffset? At, ErpShipmentEvent? Shipment, ErpInvoiceEvent? Invoice);

/// <summary><c>ErpEventOutcome</c> in the storefront contract.</summary>
/// <param name="OrderNo">The ERP order number.</param>
/// <param name="WebOrderNumber">The storefront order number.</param>
/// <param name="Type">The event type.</param>
/// <param name="Applied">False when the same event had been applied before.</param>
/// <param name="Status">The order status after the event.</param>
/// <param name="Documents">The outbound documents the event produced.</param>
public sealed record ErpEventOutcomeResponse(
    string OrderNo,
    string WebOrderNumber,
    string Type,
    bool Applied,
    string Status,
    IReadOnlyList<EdiDocumentSummaryResponse> Documents);
