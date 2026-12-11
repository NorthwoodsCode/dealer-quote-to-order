namespace DealerQuoteToOrder.Api.Security;

/// <summary>A signed-in demo user.</summary>
/// <param name="Id">Unguessable session id carried by the cookie.</param>
/// <param name="Email">Email of the seeded user.</param>
/// <param name="CreatedAt">When the user signed in.</param>
/// <param name="ExpiresAt">When the session stops being accepted.</param>
public sealed record DemoSession(string Id, string Email, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt);
