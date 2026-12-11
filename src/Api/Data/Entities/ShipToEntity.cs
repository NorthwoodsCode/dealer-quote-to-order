namespace DealerQuoteToOrder.Api.Data.Entities;

/// <summary>A customer's ship-to location as stored in the database.</summary>
public sealed class ShipToEntity
{
    /// <summary>Stable ship-to id such as <c>HOMETOWN-YARD</c>.</summary>
    public required string Id { get; init; }

    /// <summary>Owning customer id.</summary>
    public required string CustomerId { get; init; }

    /// <summary>Display name.</summary>
    public required string Name { get; set; }

    /// <summary>Street line.</summary>
    public required string Line1 { get; set; }

    /// <summary>City.</summary>
    public required string City { get; set; }

    /// <summary>State or province code.</summary>
    public required string State { get; set; }

    /// <summary>Postal code.</summary>
    public required string PostalCode { get; set; }

    /// <summary>ISO country code.</summary>
    public required string Country { get; set; }

    /// <summary>True for the customer's default ship-to.</summary>
    public required bool IsDefault { get; set; }

    /// <summary>Trading-partner location code used in EDI documents, when any.</summary>
    public string? PartnerLocationCode { get; set; }
}
