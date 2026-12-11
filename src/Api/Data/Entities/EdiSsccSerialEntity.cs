namespace DealerQuoteToOrder.Api.Data.Entities;

/// <summary>The next SSCC serial reference for one partner.</summary>
public sealed class EdiSsccSerialEntity
{
    /// <summary>The trading partner.</summary>
    public required string PartnerId { get; init; }

    /// <summary>The serial the next pack takes; starts at 1.</summary>
    public required long Next { get; set; }
}
