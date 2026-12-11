namespace DealerQuoteToOrder.Api.Contracts;

/// <summary><c>SessionOption</c> in the storefront contract: one entry of the "Sign in as…" picker.</summary>
/// <param name="Email">Seeded user email.</param>
/// <param name="DisplayName">Name shown in the picker.</param>
/// <param name="Role"><c>buyer</c> or <c>ops</c>.</param>
/// <param name="CustomerId">Customer the buyer acts for; null for ops.</param>
/// <param name="CustomerName">Customer display name; null for ops.</param>
public sealed record SessionOptionResponse(string Email, string DisplayName, string Role, string? CustomerId, string? CustomerName);

/// <summary><c>CreateSessionRequest</c> in the storefront contract.</summary>
/// <param name="Email">Email of the seeded user to sign in as.</param>
public sealed record CreateSessionRequest(string? Email);

/// <summary><c>Session.user</c> in the storefront contract.</summary>
/// <param name="Email">Signed-in email.</param>
/// <param name="DisplayName">Name shown in the header.</param>
/// <param name="Role"><c>buyer</c> or <c>ops</c>.</param>
public sealed record SessionUser(string Email, string DisplayName, string Role);

/// <summary>An id and display name pair used for the customer and ship-to references.</summary>
/// <param name="Id">Stable id.</param>
/// <param name="Name">Display name.</param>
public sealed record NamedReference(string Id, string Name);

/// <summary><c>Session</c> in the storefront contract.</summary>
/// <param name="User">The signed-in user.</param>
/// <param name="Customer">The buyer's customer; omitted for ops.</param>
/// <param name="ShipTo">The customer's default ship-to; omitted for ops.</param>
public sealed record SessionResponse(SessionUser User, NamedReference? Customer, NamedReference? ShipTo);
