namespace DealerQuoteToOrder.Api.Data.Entities;

/// <summary>A dealer account as stored in the database.</summary>
public sealed class CustomerEntity
{
    /// <summary>Stable customer id such as <c>HOMETOWN</c>.</summary>
    public required string Id { get; init; }

    /// <summary>Display name.</summary>
    public required string Name { get; set; }

    /// <summary>True when orders for this customer arrive over EDI.</summary>
    public required bool IsEdiPartner { get; set; }

    /// <summary>Ship-to locations of the customer.</summary>
    public List<ShipToEntity> ShipTos { get; init; } = [];
}
