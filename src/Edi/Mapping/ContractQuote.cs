namespace DealerQuoteToOrder.Edi.Mapping;

/// <summary>A contract price for one product in one unit at one quantity.</summary>
/// <param name="ProductId">Our catalog item number.</param>
/// <param name="ProductName">Display name.</param>
/// <param name="Uom">The unit quoted.</param>
/// <param name="UnitPrice">Contract price per <paramref name="Uom"/> at the quoted quantity, quantity breaks applied.</param>
/// <param name="Units">Every unit the product is sold in.</param>
public sealed record ContractQuote(string ProductId, string ProductName, string Uom, decimal UnitPrice, IReadOnlyList<UnitOption> Units);
