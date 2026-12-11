namespace DealerQuoteToOrder.Domain.Customers;

/// <summary>A delivery location that belongs to one customer.</summary>
/// <param name="Id">Stable ship-to code, unique across all customers.</param>
/// <param name="Name">Display name.</param>
/// <param name="Address">Delivery address.</param>
/// <param name="IsDefault">True for the location a new session starts with. Exactly one per customer.</param>
/// <param name="PartnerLocationCode">The code an EDI partner uses for this location in N1 segments; null for web-only customers.</param>
public sealed record ShipTo(string Id, string Name, Address Address, bool IsDefault, string? PartnerLocationCode = null);
