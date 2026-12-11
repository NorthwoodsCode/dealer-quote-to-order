namespace DealerQuoteToOrder.Edi.Documents;

/// <summary>A postal address from the N3 and N4 segments that follow an N1.</summary>
/// <param name="Line1">N301.</param>
/// <param name="City">N401.</param>
/// <param name="State">N402.</param>
/// <param name="PostalCode">N403.</param>
/// <param name="Country">N404.</param>
public sealed record PartyAddress(string Line1, string City, string State, string PostalCode, string Country);

/// <summary>One PO1 loop of an 850.</summary>
/// <param name="LineNumber">PO101 as written.</param>
/// <param name="Qty">PO102; zero when it is not a number.</param>
/// <param name="Uom">PO103.</param>
/// <param name="UnitPrice">PO104; zero when it is not a number.</param>
/// <param name="ProductIds">The qualifier and id pairs from PO106 onward, for example <c>BP</c> and <c>VP</c>.</param>
/// <param name="Description">PID05 of the PID that follows, when present.</param>
public sealed record PurchaseOrderLine850(string LineNumber, decimal Qty, string Uom, decimal UnitPrice, IReadOnlyDictionary<string, string> ProductIds, string? Description);

/// <summary>A purchase order as the 850 carried it, before any mapping to our catalog.</summary>
/// <param name="Purpose">BEG01.</param>
/// <param name="OrderType">BEG02.</param>
/// <param name="PoNumber">BEG03.</param>
/// <param name="PoDate">BEG05 as written.</param>
/// <param name="RequestedDeliveryDate">DTM02 of <c>DTM*002</c>, when present.</param>
/// <param name="Department">REF02 of <c>REF*DP</c>, when present.</param>
/// <param name="ShipToLocationCode">N104 of <c>N1*ST</c>, when present.</param>
/// <param name="ShipToName">N102 of <c>N1*ST</c>, when present.</param>
/// <param name="ShipToAddress">N3 and N4 under the ship-to, when present.</param>
/// <param name="Lines">The PO1 loops in order.</param>
/// <param name="LineCountDeclared">CTT01, when present and numeric.</param>
public sealed record PurchaseOrder850(
    string Purpose,
    string OrderType,
    string PoNumber,
    string PoDate,
    string? RequestedDeliveryDate,
    string? Department,
    string? ShipToLocationCode,
    string? ShipToName,
    PartyAddress? ShipToAddress,
    IReadOnlyList<PurchaseOrderLine850> Lines,
    int? LineCountDeclared);
