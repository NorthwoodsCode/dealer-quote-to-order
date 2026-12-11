namespace DealerQuoteToOrder.Domain.Catalog;

/// <summary>A unit a product is sold in.</summary>
/// <param name="Uom">Unit code: <c>EA</c>, <c>PK</c> or <c>CT</c>.</param>
/// <param name="Label">Display label, for example <c>Carton of 12</c>.</param>
/// <param name="Factor">Number of base units in one of this unit.</param>
public sealed record UnitOfMeasure(string Uom, string Label, int Factor);
