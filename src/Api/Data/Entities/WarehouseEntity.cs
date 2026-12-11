namespace DealerQuoteToOrder.Api.Data.Entities;

/// <summary>A distribution center as stored in the database.</summary>
public sealed class WarehouseEntity
{
    /// <summary>Stable warehouse id such as <c>WI1</c>.</summary>
    public required string Id { get; init; }

    /// <summary>Display name.</summary>
    public required string Name { get; set; }

    /// <summary>City.</summary>
    public required string City { get; set; }

    /// <summary>State code.</summary>
    public required string State { get; set; }
}
