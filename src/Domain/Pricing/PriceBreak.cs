namespace DealerQuoteToOrder.Domain.Pricing;

/// <summary>A quantity break: from <paramref name="MinQty"/> base units the unit price drops.</summary>
/// <param name="MinQty">Smallest quantity, in base units, at which the break applies.</param>
/// <param name="UnitPrice">Price per base unit at that quantity.</param>
public sealed record PriceBreak(int MinQty, decimal UnitPrice);
