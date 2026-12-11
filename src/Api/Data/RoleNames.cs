using DealerQuoteToOrder.Domain.Users;

namespace DealerQuoteToOrder.Api.Data;

/// <summary>Maps the domain role enum to the lowercase names used on the wire and in the database.</summary>
public static class RoleNames
{
    /// <summary>Wire name of <see cref="UserRole.Buyer"/>.</summary>
    public const string Buyer = "buyer";

    /// <summary>Wire name of <see cref="UserRole.Ops"/>.</summary>
    public const string Ops = "ops";

    /// <summary>Converts a domain role to its wire name.</summary>
    public static string ToWire(UserRole role) => role switch
    {
        UserRole.Buyer => Buyer,
        UserRole.Ops => Ops,
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, "Unknown role"),
    };
}
