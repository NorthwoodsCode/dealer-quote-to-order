namespace DealerQuoteToOrder.Api.Contracts;

/// <summary><c>SubmitOrderRequest</c> in the storefront contract.</summary>
/// <param name="PoNumber">Purchase order number, required, at most 20 characters.</param>
/// <param name="JobName">Job name, at most 30 characters.</param>
/// <param name="ShipToId">Ship-to id; the customer's default when omitted.</param>
/// <param name="Notes">Notes, at most 500 characters.</param>
public sealed record SubmitOrderRequest(string? PoNumber, string? JobName, string? ShipToId, string? Notes);

/// <summary><c>OrderSubmitted</c> in the storefront contract.</summary>
/// <param name="WebOrderNumber">The storefront order number.</param>
/// <param name="Status">Order status.</param>
/// <param name="ErpOrderNumber">Present once the ERP confirmed the order.</param>
/// <param name="PriceConfirmedAtDispatch">True when a line kept a cached price because the ERP was unavailable.</param>
public sealed record OrderSubmittedResponse(string WebOrderNumber, string Status, string? ErpOrderNumber, bool PriceConfirmedAtDispatch);

/// <summary><c>OrderSummary</c> in the storefront contract.</summary>
/// <param name="WebOrderNumber">The storefront order number.</param>
/// <param name="Status">Order status.</param>
/// <param name="PoNumber">Purchase order number.</param>
/// <param name="JobName">Job name.</param>
/// <param name="Source">Order source in lower case.</param>
/// <param name="ErpOrderNumber">ERP order number once confirmed.</param>
/// <param name="Total">Sum of the line amounts.</param>
/// <param name="Currency">ISO currency code.</param>
/// <param name="SubmittedAt">When the order was accepted.</param>
public sealed record OrderSummaryResponse(
    string WebOrderNumber,
    string Status,
    string PoNumber,
    string? JobName,
    string Source,
    string? ErpOrderNumber,
    decimal Total,
    string Currency,
    DateTimeOffset SubmittedAt);

/// <summary><c>OrderLine</c> in the storefront contract.</summary>
/// <param name="LineNumber">Line number from 1.</param>
/// <param name="ProductId">The SKU.</param>
/// <param name="ProductName">Product name at submit.</param>
/// <param name="Uom">Unit code.</param>
/// <param name="Qty">Quantity.</param>
/// <param name="UnitPrice">Unit price at submit.</param>
/// <param name="ExtendedPrice">Line amount.</param>
/// <param name="ErpLineNumber">The ERP's line number once it reached the ERP.</param>
/// <param name="Configuration">The configuration of a configured line.</param>
public sealed record OrderLineResponse(
    int LineNumber,
    string ProductId,
    string ProductName,
    string Uom,
    int Qty,
    decimal UnitPrice,
    decimal ExtendedPrice,
    string? ErpLineNumber,
    LineConfigurationResponse? Configuration);

/// <summary><c>TimelineEvent</c> in the storefront contract.</summary>
/// <param name="At">When the step happened.</param>
/// <param name="Step">Step name.</param>
/// <param name="Message">Plain-language description.</param>
/// <param name="TraceId">Trace id of the request or dispatch.</param>
public sealed record TimelineEventResponse(DateTimeOffset At, string Step, string Message, string? TraceId);

/// <summary><c>OrderShipment</c> in the storefront contract.</summary>
/// <param name="ShippedAt">When the ERP shipped the order.</param>
/// <param name="Carrier">Carrier code.</param>
/// <param name="CarrierName">Carrier name.</param>
/// <param name="BillOfLading">Bill of lading.</param>
/// <param name="PackCount">Number of packs.</param>
/// <param name="Ssccs">The SSCC-18 numbers assigned to the packs, for an EDI order.</param>
public sealed record OrderShipmentResponse(
    DateTimeOffset ShippedAt,
    string Carrier,
    string? CarrierName,
    string BillOfLading,
    int PackCount,
    IReadOnlyList<string>? Ssccs);

/// <summary><c>OrderInvoice</c> in the storefront contract.</summary>
/// <param name="InvoicedAt">When the ERP invoiced the order.</param>
/// <param name="InvoiceNumber">Invoice number.</param>
/// <param name="Amount">Invoice amount.</param>
/// <param name="Currency">ISO currency code.</param>
public sealed record OrderInvoiceResponse(DateTimeOffset InvoicedAt, string InvoiceNumber, decimal Amount, string Currency);

/// <summary><c>Order</c> in the storefront contract.</summary>
/// <param name="WebOrderNumber">The storefront order number.</param>
/// <param name="Status">Order status.</param>
/// <param name="Source">Order source in lower case.</param>
/// <param name="PoNumber">Purchase order number.</param>
/// <param name="JobName">Job name.</param>
/// <param name="Notes">Notes.</param>
/// <param name="Customer">The customer.</param>
/// <param name="ShipTo">The ship-to.</param>
/// <param name="Lines">The lines.</param>
/// <param name="Total">Sum of the line amounts.</param>
/// <param name="Currency">ISO currency code.</param>
/// <param name="ErpOrderNumber">ERP order number once confirmed.</param>
/// <param name="ErpBatchNumber">ERP batch number once the batch exists.</param>
/// <param name="PriceConfirmedAtDispatch">True when a line kept a cached price at submit.</param>
/// <param name="PartnerId">The EDI trading partner, for an order that came in as an 850.</param>
/// <param name="Shipment">What the ERP reported when the order shipped.</param>
/// <param name="Invoice">What the ERP reported when the order was invoiced.</param>
/// <param name="SubmittedAt">When the order was accepted.</param>
/// <param name="Timeline">The status timeline, oldest first.</param>
public sealed record OrderResponse(
    string WebOrderNumber,
    string Status,
    string Source,
    string PoNumber,
    string? JobName,
    string? Notes,
    NamedReference Customer,
    NamedReference ShipTo,
    IReadOnlyList<OrderLineResponse> Lines,
    decimal Total,
    string Currency,
    string? ErpOrderNumber,
    string? ErpBatchNumber,
    bool PriceConfirmedAtDispatch,
    string? PartnerId,
    OrderShipmentResponse? Shipment,
    OrderInvoiceResponse? Invoice,
    DateTimeOffset SubmittedAt,
    IReadOnlyList<TimelineEventResponse> Timeline);
