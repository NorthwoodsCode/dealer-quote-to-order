using System.Text.Json.Serialization;

namespace DealerQuoteToOrder.MockErp.Auth;

/// <summary><c>TokenResponse</c> in the MockErp contract (RFC 6749 §5.1).</summary>
/// <param name="AccessToken">Opaque token value.</param>
/// <param name="TokenType">Always <c>Bearer</c>.</param>
/// <param name="ExpiresIn">Seconds until expiry.</param>
/// <param name="Scope">Granted scope, when one was requested.</param>
public sealed record TokenResponse(
    [property: JsonPropertyName("access_token")] string AccessToken,
    [property: JsonPropertyName("token_type")] string TokenType,
    [property: JsonPropertyName("expires_in")] int ExpiresIn,
    [property: JsonPropertyName("scope")] string? Scope);

/// <summary><c>OAuthError</c> in the MockErp contract (RFC 6749 §5.2).</summary>
/// <param name="Error">One of <c>invalid_request</c>, <c>invalid_client</c>, <c>invalid_grant</c>, <c>unsupported_grant_type</c>.</param>
/// <param name="ErrorDescription">Human-readable reason.</param>
public sealed record OAuthError(
    [property: JsonPropertyName("error")] string Error,
    [property: JsonPropertyName("error_description")] string ErrorDescription);
