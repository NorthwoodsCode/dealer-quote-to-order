namespace DealerQuoteToOrder.Domain.Customers;

/// <summary>A dealer that buys from Northwoods Demo Supply.</summary>
/// <param name="Id">Stable customer code, for example <c>HOMETOWN</c>.</param>
/// <param name="Name">Display name.</param>
/// <param name="IsEdiPartner">True when this customer sends orders as X12 850 documents.</param>
/// <param name="ShipTos">Delivery locations. Exactly one is marked default.</param>
public sealed record Customer(string Id, string Name, bool IsEdiPartner, IReadOnlyList<ShipTo> ShipTos)
{
    /// <summary>The delivery location a new session starts with.</summary>
    public ShipTo DefaultShipTo => ShipTos.Single(shipTo => shipTo.IsDefault);
}
