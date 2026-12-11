namespace DealerQuoteToOrder.Api.Erp;

/// <summary>A price the ERP quoted.</summary>
/// <param name="ProductId">Product SKU.</param>
/// <param name="Uom">Unit of measure.</param>
/// <param name="Qty">Quantity priced.</param>
/// <param name="UnitPrice">Contract unit price at that quantity.</param>
/// <param name="ExtendedPrice">Line amount.</param>
/// <param name="ListPrice">List price per unit.</param>
/// <param name="Currency">ISO currency code.</param>
public sealed record ErpPrice(string ProductId, string Uom, int Qty, decimal UnitPrice, decimal ExtendedPrice, decimal ListPrice, string Currency);

/// <summary>A quantity break the ERP lists.</summary>
/// <param name="MinQty">Minimum quantity in the requested unit.</param>
/// <param name="UnitPrice">Unit price at or above that quantity.</param>
public sealed record ErpPriceBreak(int MinQty, decimal UnitPrice);

/// <summary>Availability of a product in one warehouse.</summary>
/// <param name="WarehouseId">Warehouse id.</param>
/// <param name="Quantity">Units available, in the base unit.</param>
/// <param name="Uom">The unit the quantity is in.</param>
public sealed record ErpStock(string WarehouseId, int Quantity, string Uom);

/// <summary>The header of a batch order.</summary>
/// <param name="CustomerId">Customer number.</param>
/// <param name="WebOrderNumber">The storefront's order number, carried as the customer reference.</param>
/// <param name="PoNumber">Customer purchase order number.</param>
/// <param name="JobName">Optional job name.</param>
/// <param name="ShipToId">Ship-to id.</param>
/// <param name="WarehouseId">Warehouse that ships the order.</param>
/// <param name="Currency">ISO currency code.</param>
public sealed record ErpBatchHead(string CustomerId, string WebOrderNumber, string PoNumber, string? JobName, string ShipToId, string WarehouseId, string Currency);

/// <summary>One line of a batch order.</summary>
/// <param name="ProductId">Product SKU.</param>
/// <param name="Qty">Quantity in <paramref name="Uom"/>.</param>
/// <param name="Uom">Unit of measure.</param>
/// <param name="UnitPrice">Unit price the storefront quoted.</param>
/// <param name="ProductName">Description sent with the line.</param>
/// <param name="Reference">The storefront's reference for the line, <c>&lt;webOrderNumber&gt;/&lt;lineNumber&gt;</c>, sent in <c>CUOR</c>.</param>
public sealed record ErpBatchLine(string ProductId, int Qty, string Uom, decimal UnitPrice, string ProductName, string Reference);

/// <summary>A confirmed ERP order as read back.</summary>
/// <param name="OrderNumber">The ERP customer order number.</param>
/// <param name="CustomerId">Customer number.</param>
/// <param name="CustomerOrderRef">The reference the storefront sent, its web order number.</param>
/// <param name="Status">ERP status code.</param>
public sealed record ErpHead(string OrderNumber, string CustomerId, string? CustomerOrderRef, string Status);

/// <summary>A batch head as read back: how far the ERP got with it.</summary>
/// <param name="BatchNumber">The batch number.</param>
/// <param name="Status">ERP status code: <c>05</c> while the batch is open, <c>22</c> once confirmed.</param>
/// <param name="CustomerReference">The reference the storefront sent, its web order number.</param>
/// <param name="ConfirmedOrderNumber">The customer order number Confirm produced, or null while the batch is open.</param>
public sealed record ErpBatchStatus(string BatchNumber, string Status, string? CustomerReference, string? ConfirmedOrderNumber)
{
    /// <summary>The status code of a batch that Confirm has turned into an order.</summary>
    public const string ConfirmedStatus = "22";

    /// <summary>True when Confirm already created the order.</summary>
    public bool IsConfirmed => Status == ConfirmedStatus && ConfirmedOrderNumber is not null;
}

/// <summary>A line already stored on a batch.</summary>
/// <param name="LineNumber">The ERP line number (<c>PONR</c>).</param>
/// <param name="ProductId">Product SKU (<c>ITNO</c>).</param>
/// <param name="Qty">Ordered quantity (<c>ORQT</c>).</param>
/// <param name="Reference">The reference the storefront sent with the line (<c>CUOR</c>), or null when none was stored.</param>
public sealed record ErpBatchLineRef(string LineNumber, string ProductId, int Qty, string? Reference);

/// <summary>The ERP mock's fault injection; every member is present on read and optional on write.</summary>
/// <param name="LatencyMs">Delay added to every call, from 0 to 60000.</param>
/// <param name="ErrorRate">Share of execute calls answered with HTTP 500, from 0 to 1.</param>
/// <param name="Down">When true every call answers HTTP 503.</param>
/// <param name="TimeoutAfterCommit">One shot: the next Confirm creates the order and then answers HTTP 504.</param>
public sealed record ChaosSettings(int? LatencyMs, double? ErrorRate, bool? Down, bool? TimeoutAfterCommit);

/// <summary>One line of a batch or confirmed order in the ERP inspection snapshot.</summary>
/// <param name="Ponr">Line number.</param>
/// <param name="Itno">Item number.</param>
/// <param name="Itds">Item description.</param>
/// <param name="Orqt">Ordered quantity.</param>
/// <param name="Alun">Unit of measure.</param>
/// <param name="Sapr">Sales price.</param>
/// <param name="Whlo">Warehouse.</param>
/// <param name="Cuor">The storefront's line reference.</param>
public sealed record ErpSnapshotLine(string Ponr, string Itno, string? Itds, string Orqt, string Alun, string Sapr, string Whlo, string? Cuor);

/// <summary>A batch head in the ERP inspection snapshot.</summary>
/// <param name="Orno">Batch number.</param>
/// <param name="Status">Open or Confirmed.</param>
/// <param name="Cuno">Customer number.</param>
/// <param name="Cuor">Customer order reference, the web order number.</param>
/// <param name="Oref">Our reference.</param>
/// <param name="Yref">Reference at customer.</param>
/// <param name="ConfirmedOrno">The customer order number Confirm produced.</param>
/// <param name="Lines">Lines added so far.</param>
/// <param name="CreatedAt">When the batch was created.</param>
public sealed record ErpSnapshotBatch(string Orno, string Status, string Cuno, string? Cuor, string? Oref, string? Yref, string? ConfirmedOrno, IReadOnlyList<ErpSnapshotLine> Lines, DateTimeOffset CreatedAt);

/// <summary>A confirmed customer order in the ERP inspection snapshot.</summary>
/// <param name="Orno">Customer order number.</param>
/// <param name="BatchOrno">The batch it came from.</param>
/// <param name="Cuno">Customer number.</param>
/// <param name="Cuor">Customer order reference, the web order number.</param>
/// <param name="Oref">Our reference.</param>
/// <param name="Yref">Reference at customer.</param>
/// <param name="Orst">Highest status.</param>
/// <param name="Orsl">Lowest status.</param>
/// <param name="Lines">The order lines.</param>
/// <param name="ConfirmedAt">When Confirm ran.</param>
/// <param name="Shipment">The shipment and invoice, once the order has shipped.</param>
public sealed record ErpSnapshotOrder(string Orno, string BatchOrno, string Cuno, string? Cuor, string? Oref, string? Yref, string Orst, string Orsl, IReadOnlyList<ErpSnapshotLine> Lines, DateTimeOffset ConfirmedAt, ErpShipment? Shipment = null);

/// <summary>What the ERP mock recorded when it shipped and invoiced an order.</summary>
/// <param name="ShippedAt">When the mock shipped the order.</param>
/// <param name="Carrier">Carrier code.</param>
/// <param name="CarrierName">Carrier name.</param>
/// <param name="BillOfLading">Bill of lading number.</param>
/// <param name="PackCount">Number of packs.</param>
/// <param name="PackWeightsLbs">One weight per pack, in pounds.</param>
/// <param name="InvoiceNumber">Invoice number.</param>
/// <param name="InvoiceAmount">Invoice amount.</param>
/// <param name="Currency">Invoice currency.</param>
public sealed record ErpShipment(
    DateTimeOffset ShippedAt,
    string Carrier,
    string CarrierName,
    string BillOfLading,
    int PackCount,
    IReadOnlyList<decimal> PackWeightsLbs,
    string InvoiceNumber,
    decimal InvoiceAmount,
    string Currency);

/// <summary>Optional inputs of a ship call; the ERP mock fills what is left out.</summary>
/// <param name="Carrier">Carrier code.</param>
/// <param name="CarrierName">Carrier name.</param>
/// <param name="BillOfLading">Bill of lading number.</param>
/// <param name="PackCount">Number of packs.</param>
/// <param name="PackWeightsLbs">One weight per pack, in pounds.</param>
public sealed record ErpShipRequest(string? Carrier, string? CarrierName, string? BillOfLading, int? PackCount, IReadOnlyList<decimal>? PackWeightsLbs);

/// <summary>What shipping an order recorded in the ERP mock.</summary>
/// <param name="Orno">The customer order number.</param>
/// <param name="Shipment">The shipment and invoice.</param>
/// <param name="Posted">The event types the Api accepted, in order.</param>
public sealed record ErpShipOutcome(string Orno, ErpShipment Shipment, IReadOnlyList<string> Posted);

/// <summary>Everything the ERP mock holds, batch heads and confirmed orders separately.</summary>
/// <param name="Batches">Batch heads in creation order.</param>
/// <param name="Orders">Confirmed orders in creation order.</param>
public sealed record ErpOrdersSnapshot(IReadOnlyList<ErpSnapshotBatch> Batches, IReadOnlyList<ErpSnapshotOrder> Orders);

/// <summary>Defaults the storefront sends to the ERP when the caller names none.</summary>
public static class ErpDefaults
{
    /// <summary>The warehouse that prices, availability and orders refer to.</summary>
    public const string Warehouse = "WI1";

    /// <summary>The currency every price and order uses.</summary>
    public const string Currency = "USD";
}

/// <summary>Names of the two HTTP clients that talk to the ERP.</summary>
public static class ErpClientNames
{
    /// <summary>Idempotent reads: short budget, jittered retry, circuit breaker.</summary>
    public const string Read = "erp-read";

    /// <summary>Writes: longer budget, never retried by the pipeline.</summary>
    public const string Write = "erp-write";
}
