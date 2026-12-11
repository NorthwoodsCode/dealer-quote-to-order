namespace DealerQuoteToOrder.Api.Edi;

/// <summary>The transaction set values of <c>EdiDocumentType</c> in the storefront contract.</summary>
public static class EdiDocumentTypes
{
    /// <summary>Purchase order.</summary>
    public const string PurchaseOrder = "850";

    /// <summary>Functional acknowledgment.</summary>
    public const string FunctionalAck = "997";

    /// <summary>Purchase order acknowledgment.</summary>
    public const string PurchaseOrderAck = "855";

    /// <summary>Advance ship notice.</summary>
    public const string ShipNotice = "856";

    /// <summary>Invoice.</summary>
    public const string Invoice = "810";

    /// <summary>An inbound document that could not be read.</summary>
    public const string Unknown = "unknown";

    /// <summary>Every value, in the order the contract lists them.</summary>
    public static IReadOnlyList<string> All { get; } = [PurchaseOrder, FunctionalAck, PurchaseOrderAck, ShipNotice, Invoice, Unknown];
}

/// <summary>The values of <c>EdiDocumentStatus</c> in the storefront contract.</summary>
public static class EdiDocumentStatuses
{
    /// <summary>Stored, not yet decided.</summary>
    public const string Received = "Received";

    /// <summary>The envelope was rejected or no line could be ordered.</summary>
    public const string Rejected = "Rejected";

    /// <summary>The same purchase order number was already ordered or held.</summary>
    public const string Duplicate = "Duplicate";

    /// <summary>A price was beyond tolerance and the partner's action is to hold.</summary>
    public const string Held = "Held";

    /// <summary>The order could not be created.</summary>
    public const string Failed = "Failed";

    /// <summary>An order was created.</summary>
    public const string Ordered = "Ordered";

    /// <summary>An outbound document was written.</summary>
    public const string Sent = "Sent";

    /// <summary>Every value, in the order the contract lists them.</summary>
    public static IReadOnlyList<string> All { get; } = [Received, Rejected, Duplicate, Held, Failed, Ordered, Sent];
}
