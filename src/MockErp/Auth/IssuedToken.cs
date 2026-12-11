namespace DealerQuoteToOrder.MockErp.Auth;

/// <summary>A bearer token the mock has issued.</summary>
/// <param name="AccessToken">Opaque token value.</param>
/// <param name="GrantType">Grant that produced it.</param>
/// <param name="Scope">Requested scope, when any.</param>
/// <param name="IssuedAt">Issue time.</param>
/// <param name="ExpiresAt">Expiry time.</param>
public sealed record IssuedToken(string AccessToken, string GrantType, string? Scope, DateTimeOffset IssuedAt, DateTimeOffset ExpiresAt);
