namespace DealerQuoteToOrder.Edi.Mapping;

/// <summary>A unit a product is sold in.</summary>
/// <param name="Uom">Unit code.</param>
/// <param name="Factor">Base units in one of this unit; 1 for the base unit.</param>
public sealed record UnitOption(string Uom, int Factor);
