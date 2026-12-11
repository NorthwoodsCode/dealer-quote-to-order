namespace DealerQuoteToOrder.Edi.Partners;

/// <summary>What a partner's unit code means to us: one of our unit codes and how many of it one partner unit stands for.</summary>
/// <param name="Uom">Our unit code.</param>
/// <param name="Factor">Our units in one partner unit; 1 translates the code only, more converts the quantity and price.</param>
public sealed record UnitMapping(string Uom, int Factor);
