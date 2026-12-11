namespace DealerQuoteToOrder.Edi.Mapping;

/// <summary>What happened to one PO line; becomes the ACK01 code of the 855.</summary>
public enum LineStatus
{
    /// <summary>ACK01 <c>IA</c>: accepted as ordered.</summary>
    Accepted,

    /// <summary>ACK01 <c>IP</c>: accepted, price changed.</summary>
    PriceChanged,

    /// <summary>ACK01 <c>IQ</c>: accepted, quantity changed.</summary>
    QuantityChanged,

    /// <summary>ACK01 <c>IR</c>: rejected.</summary>
    Rejected,
}

/// <summary>Spellings of <see cref="LineStatus"/>.</summary>
public static class LineStatusExtensions
{
    /// <summary>The ACK01 code.</summary>
    /// <param name="status">The status.</param>
    public static string ToAckCode(this LineStatus status) => status switch
    {
        LineStatus.Accepted => "IA",
        LineStatus.PriceChanged => "IP",
        LineStatus.QuantityChanged => "IQ",
        _ => "IR",
    };

    /// <summary>The storefront contract's value: <c>accepted</c>, <c>price-changed</c>, <c>quantity-changed</c> or <c>rejected</c>.</summary>
    /// <param name="status">The status.</param>
    public static string ToWire(this LineStatus status) => status switch
    {
        LineStatus.Accepted => "accepted",
        LineStatus.PriceChanged => "price-changed",
        LineStatus.QuantityChanged => "quantity-changed",
        _ => "rejected",
    };
}
