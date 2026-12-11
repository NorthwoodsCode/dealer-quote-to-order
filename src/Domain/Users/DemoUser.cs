namespace DealerQuoteToOrder.Domain.Users;

/// <summary>A seeded identity offered by the "Sign in as…" picker. No passwords exist in the demo.</summary>
/// <param name="Email">Sign-in identifier, unique.</param>
/// <param name="DisplayName">Name shown in the header.</param>
/// <param name="Role">Buyer or ops.</param>
/// <param name="CustomerId">The customer a buyer acts for; null for the ops user.</param>
public sealed record DemoUser(string Email, string DisplayName, UserRole Role, string? CustomerId);
