namespace DealerQuoteToOrder.Api.Data.Entities;

/// <summary>The next control number of one kind for one partner.</summary>
public sealed class EdiControlNumberEntity
{
    /// <summary>The trading partner.</summary>
    public required string PartnerId { get; init; }

    /// <summary><c>ISA</c>, <c>GS</c> or <c>ST</c>.</summary>
    public required string Kind { get; init; }

    /// <summary>The number the next outbound document takes; starts at 1.</summary>
    public required long Next { get; set; }
}
