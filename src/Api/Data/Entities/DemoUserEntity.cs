namespace DealerQuoteToOrder.Api.Data.Entities;

/// <summary>A seeded demo user as stored in the database. No passwords exist.</summary>
public sealed class DemoUserEntity
{
    /// <summary>Email address, which is the primary key.</summary>
    public required string Email { get; init; }

    /// <summary>Name shown in the header after sign-in.</summary>
    public required string DisplayName { get; set; }

    /// <summary>Role name as it appears on the wire: <c>buyer</c> or <c>ops</c>.</summary>
    public required string Role { get; set; }

    /// <summary>Customer the user buys for; null for the ops user.</summary>
    public string? CustomerId { get; set; }
}
