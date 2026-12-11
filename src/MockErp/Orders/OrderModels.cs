using System.Text.Json.Serialization;

namespace DealerQuoteToOrder.MockErp.Orders;

/// <summary>Lifecycle of a batch order head.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum BatchStatus
{
    /// <summary>Accepting lines.</summary>
    Open,

    /// <summary>Turned into a customer order by Confirm.</summary>
    Confirmed,
}

/// <summary>One line of a batch or customer order; every value is a string, as MI returns them.</summary>
/// <param name="Ponr">Line number, "1", "2", ...</param>
/// <param name="Itno">Item number.</param>
/// <param name="Itds">Item description.</param>
/// <param name="Orqt">Ordered quantity.</param>
/// <param name="Alun">Alternate unit of measure.</param>
/// <param name="Sapr">Sales price.</param>
/// <param name="Whlo">Warehouse.</param>
/// <param name="Dwdt">Requested delivery date on the line.</param>
/// <param name="Cuor">The caller's reference for the line, when it sent one.</param>
public sealed record BatchLine(
    string Ponr,
    string Itno,
    string? Itds,
    string Orqt,
    string Alun,
    string Sapr,
    string Whlo,
    string? Dwdt,
    string? Cuor);

/// <summary>A batch order head created by AddBatchHead.</summary>
/// <param name="Orno">Batch number, <c>B</c> and six digits.</param>
/// <param name="Status">Open or Confirmed.</param>
/// <param name="Cuno">Customer number.</param>
/// <param name="Cuor">Customer's order number.</param>
/// <param name="Oref">Our reference.</param>
/// <param name="Yref">Reference at customer.</param>
/// <param name="Nref">Reference number.</param>
/// <param name="Adid">Delivery address id.</param>
/// <param name="Whlo">Warehouse.</param>
/// <param name="Rldt">Requested delivery date.</param>
/// <param name="Ortp">Order type.</param>
/// <param name="Cucd">Currency code.</param>
/// <param name="ConfirmedOrno">The customer order number once confirmed.</param>
/// <param name="Lines">Lines added so far.</param>
/// <param name="CreatedAt">When the batch was created.</param>
public sealed record Batch(
    string Orno,
    BatchStatus Status,
    string Cuno,
    string? Cuor,
    string? Oref,
    string? Yref,
    string? Nref,
    string? Adid,
    string? Whlo,
    string? Rldt,
    string? Ortp,
    string? Cucd,
    string? ConfirmedOrno,
    IReadOnlyList<BatchLine> Lines,
    DateTimeOffset CreatedAt);

/// <summary>A customer order produced by Confirm.</summary>
/// <param name="Orno">Customer order number, <c>CO</c> and six digits.</param>
/// <param name="BatchOrno">The batch it came from.</param>
/// <param name="Cuno">Customer number.</param>
/// <param name="Cuor">Customer's order number.</param>
/// <param name="Oref">Our reference.</param>
/// <param name="Yref">Reference at customer.</param>
/// <param name="Orst">Highest status; 22 after Confirm.</param>
/// <param name="Orsl">Lowest status; 22 after Confirm.</param>
/// <param name="Lines">Copied batch lines.</param>
/// <param name="ConfirmedAt">When Confirm ran.</param>
/// <param name="Shipment">Set once the order has shipped and been invoiced.</param>
public sealed record ConfirmedOrder(
    string Orno,
    string BatchOrno,
    string Cuno,
    string? Cuor,
    string? Oref,
    string? Yref,
    string Orst,
    string Orsl,
    IReadOnlyList<BatchLine> Lines,
    DateTimeOffset ConfirmedAt,
    Shipment? Shipment = null);

/// <summary>What shipping a confirmed order recorded: the shipment and the invoice for it.</summary>
/// <param name="ShippedAt">When the mock shipped the order.</param>
/// <param name="Carrier">Carrier code.</param>
/// <param name="CarrierName">Carrier name.</param>
/// <param name="BillOfLading">Bill of lading number.</param>
/// <param name="PackCount">Number of packs.</param>
/// <param name="PackWeightsLbs">One weight per pack, in pounds.</param>
/// <param name="InvoiceNumber">Invoice number, <c>IN</c> and six digits.</param>
/// <param name="InvoiceAmount">Sum of price times quantity over the order lines.</param>
/// <param name="Currency">Invoice currency.</param>
public sealed record Shipment(
    DateTimeOffset ShippedAt,
    string Carrier,
    string CarrierName,
    string BillOfLading,
    int PackCount,
    IReadOnlyList<decimal> PackWeightsLbs,
    string InvoiceNumber,
    decimal InvoiceAmount,
    string Currency);

/// <summary>Optional inputs of a ship call; null values take their defaults.</summary>
/// <param name="Carrier">Carrier code, 2 to 4 characters.</param>
/// <param name="CarrierName">Carrier name, up to 60 characters.</param>
/// <param name="BillOfLading">Bill of lading, up to 30 characters.</param>
/// <param name="PackCount">Number of packs, 1 to 999.</param>
/// <param name="PackWeightsLbs">One weight per pack, in pounds.</param>
public sealed record ShipRequest(
    string? Carrier,
    string? CarrierName,
    string? BillOfLading,
    int? PackCount,
    IReadOnlyList<decimal>? PackWeightsLbs);

/// <summary>Everything the mock holds, batches and confirmed orders separately.</summary>
/// <param name="Batches">Batch heads in creation order.</param>
/// <param name="Orders">Confirmed orders in creation order.</param>
public sealed record OrdersSnapshot(IReadOnlyList<Batch> Batches, IReadOnlyList<ConfirmedOrder> Orders);

/// <summary>Optional inputs of AddBatchHead.</summary>
/// <param name="Ortp">Order type.</param>
/// <param name="Rldt">Requested delivery date.</param>
/// <param name="Cuor">Customer's order number.</param>
/// <param name="Oref">Our reference.</param>
/// <param name="Yref">Reference at customer.</param>
/// <param name="Nref">Reference number.</param>
/// <param name="Adid">Delivery address id.</param>
/// <param name="Whlo">Warehouse.</param>
/// <param name="Cucd">Currency code.</param>
public sealed record BatchHeadOptions(
    string? Ortp,
    string? Rldt,
    string? Cuor,
    string? Oref,
    string? Yref,
    string? Nref,
    string? Adid,
    string? Whlo,
    string? Cucd);

/// <summary>Inputs of AddBatchLine after validation; null optionals take their defaults.</summary>
/// <param name="Itno">Item number.</param>
/// <param name="Orqt">Ordered quantity.</param>
/// <param name="Alun">Alternate unit of measure.</param>
/// <param name="Sapr">Sales price.</param>
/// <param name="Whlo">Warehouse.</param>
/// <param name="Dwdt">Requested delivery date on the line.</param>
/// <param name="Itds">Item description.</param>
/// <param name="Cuor">The caller's reference for the line.</param>
public sealed record BatchLineInput(string Itno, string? Orqt, string? Alun, string? Sapr, string? Whlo, string? Dwdt, string? Itds, string? Cuor);

/// <summary>Why a store operation did not succeed.</summary>
public enum StoreFailure
{
    /// <summary>The operation succeeded.</summary>
    None,

    /// <summary>No such batch or order.</summary>
    NotFound,

    /// <summary>The batch was already confirmed.</summary>
    AlreadyConfirmed,

    /// <summary>The batch has no lines.</summary>
    EmptyBatch,

    /// <summary>The order has already shipped.</summary>
    AlreadyShipped,
}
