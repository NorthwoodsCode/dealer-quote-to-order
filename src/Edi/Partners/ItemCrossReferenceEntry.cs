namespace DealerQuoteToOrder.Edi.Partners;

/// <summary>One row of a partner's item cross-reference.</summary>
/// <param name="BuyerPartNumber">The partner's part number (PO1 qualifier <c>BP</c>).</param>
/// <param name="ProductId">Our catalog item number.</param>
/// <param name="Description">The partner's description of the item.</param>
public sealed record ItemCrossReferenceEntry(string BuyerPartNumber, string ProductId, string Description);
