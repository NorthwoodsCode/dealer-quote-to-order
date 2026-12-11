namespace DealerQuoteToOrder.Edi.Playground;

/// <summary><c>EdiSegment</c> in the storefront contract.</summary>
/// <param name="Position">One-based position in the interchange.</param>
/// <param name="Id">Segment id.</param>
/// <param name="Elements">Elements after the id, as written.</param>
public sealed record EdiSegment(int Position, string Id, IReadOnlyList<string> Elements);

/// <summary><c>EdiValidationError</c> in the storefront contract.</summary>
/// <param name="Code">X12 code, or a reader code.</param>
/// <param name="Message">Plain-language description.</param>
/// <param name="SegmentId">The segment concerned.</param>
/// <param name="SegmentPosition">Its position in the interchange.</param>
public sealed record EdiValidationError(string Code, string Message, string? SegmentId, int? SegmentPosition);

/// <summary><c>EdiEnvelopeValidation</c> in the storefront contract.</summary>
/// <param name="Status"><c>accepted</c>, <c>accepted-with-errors</c> or <c>rejected</c>.</param>
/// <param name="InterchangeControlNumber">ISA13.</param>
/// <param name="GroupControlNumber">GS06.</param>
/// <param name="TransactionControlNumber">ST02.</param>
/// <param name="SenderId">ISA06.</param>
/// <param name="ReceiverId">ISA08.</param>
/// <param name="Errors">Everything wrong, possibly empty.</param>
public sealed record EdiEnvelopeValidation(
    string Status,
    string? InterchangeControlNumber,
    string? GroupControlNumber,
    string? TransactionControlNumber,
    string? SenderId,
    string? ReceiverId,
    IReadOnlyList<EdiValidationError> Errors);

/// <summary><c>EdiPurchaseOrderLine</c> in the storefront contract.</summary>
/// <param name="LineNumber">PO101 as written.</param>
/// <param name="Qty">PO102.</param>
/// <param name="Uom">PO103.</param>
/// <param name="UnitPrice">PO104.</param>
/// <param name="ProductIds">Qualifier to id pairs.</param>
/// <param name="Description">PID05.</param>
public sealed record EdiPurchaseOrderLine(string LineNumber, decimal Qty, string Uom, decimal UnitPrice, IReadOnlyDictionary<string, string> ProductIds, string? Description);

/// <summary><c>EdiPurchaseOrder</c> in the storefront contract.</summary>
/// <param name="PoNumber">BEG03.</param>
/// <param name="Purpose">BEG01.</param>
/// <param name="OrderType">BEG02.</param>
/// <param name="PoDate">BEG05.</param>
/// <param name="RequestedDeliveryDate">DTM*002.</param>
/// <param name="Department">REF*DP.</param>
/// <param name="ShipToLocationCode">N104 of N1*ST.</param>
/// <param name="ShipToName">N102 of N1*ST.</param>
/// <param name="Lines">The PO1 loops.</param>
/// <param name="LineCountDeclared">CTT01.</param>
public sealed record EdiPurchaseOrder(
    string PoNumber,
    string Purpose,
    string OrderType,
    string PoDate,
    string? RequestedDeliveryDate,
    string? Department,
    string? ShipToLocationCode,
    string? ShipToName,
    IReadOnlyList<EdiPurchaseOrderLine> Lines,
    int? LineCountDeclared);

/// <summary><c>EdiMappedLine</c> in the storefront contract.</summary>
/// <param name="PoLineNumber">PO101.</param>
/// <param name="BuyerPartNumber">The BP id.</param>
/// <param name="ProductId">Our item number.</param>
/// <param name="ProductName">Our display name.</param>
/// <param name="Uom">Our unit.</param>
/// <param name="Qty">Quantity in our unit.</param>
/// <param name="PoUnitPrice">The PO price.</param>
/// <param name="ContractUnitPrice">The contract price.</param>
/// <param name="UnitPrice">The price accepted at.</param>
/// <param name="Status"><c>accepted</c>, <c>price-changed</c>, <c>quantity-changed</c> or <c>rejected</c>.</param>
/// <param name="Reason">Why.</param>
/// <param name="VariancePercent">Percent difference.</param>
/// <param name="DollarImpact">Signed dollar difference for the line.</param>
/// <param name="WithinTolerance">Inside the profile's tolerance.</param>
public sealed record EdiMappedLine(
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

/// <summary><c>EdiMapping</c> in the storefront contract.</summary>
/// <param name="CustomerId">The partner's customer.</param>
/// <param name="ShipToId">Our ship-to.</param>
/// <param name="ShipToError">Why the ship-to is missing.</param>
/// <param name="RequestedDeliveryDate">As a date.</param>
/// <param name="Lines">One per PO line.</param>
/// <param name="Hold">The profile holds the document.</param>
/// <param name="AcknowledgmentType"><c>AD</c>, <c>AC</c> or <c>RJ</c>.</param>
public sealed record EdiMapping(
    string CustomerId,
    string? ShipToId,
    string? ShipToError,
    DateOnly? RequestedDeliveryDate,
    IReadOnlyList<EdiMappedLine> Lines,
    bool Hold,
    string AcknowledgmentType);

/// <summary><c>EdiPlaygroundResult</c> in the storefront contract.</summary>
/// <param name="PartnerId">The partner run against.</param>
/// <param name="Segments">The segments read.</param>
/// <param name="Envelope">The envelope check.</param>
/// <param name="Document">The parsed 850.</param>
/// <param name="Mapping">The mapping.</param>
/// <param name="Ack997">The 997 text.</param>
/// <param name="Ack855">The 855 text.</param>
public sealed record EdiPlaygroundResult(
    string PartnerId,
    IReadOnlyList<EdiSegment> Segments,
    EdiEnvelopeValidation Envelope,
    EdiPurchaseOrder? Document,
    EdiMapping? Mapping,
    string? Ack997,
    string? Ack855);

/// <summary>The output of the preview's <c>ParseInterchange</c>: segments, envelope validation and the parsed 850, or the reader's message.</summary>
/// <param name="Segments">The segments read; empty on a reader error.</param>
/// <param name="Envelope">The envelope check.</param>
/// <param name="Document">The parsed 850, when one was accepted.</param>
/// <param name="Error">The reader's message when the text could not be read.</param>
public sealed record EdiParseResult(IReadOnlyList<EdiSegment> Segments, EdiEnvelopeValidation Envelope, EdiPurchaseOrder? Document, string? Error);

/// <summary>The input of the preview's <c>ParseInterchange</c>.</summary>
/// <param name="Content">The X12 text.</param>
public sealed record EdiParseRequest(string? Content);

/// <summary>The input of the preview's <c>BuildAcknowledgments</c>.</summary>
/// <param name="PartnerId">The partner id; it must equal the profile's id.</param>
/// <param name="Content">The X12 text.</param>
/// <param name="Profile">The partner profile JSON as a string.</param>
/// <param name="Items">The item cross-reference CSV text.</param>
/// <param name="AsOf">The moment to stamp; the current time when absent.</param>
public sealed record EdiAcknowledgeRequest(string? PartnerId, string? Content, string? Profile, string? Items, DateTimeOffset? AsOf);
