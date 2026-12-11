namespace DealerQuoteToOrder.Api.Contracts;

/// <summary><c>DealerToken</c> in the storefront contract.</summary>
/// <param name="CustomerId">The customer the token acts for.</param>
/// <param name="CustomerName">The customer's display name.</param>
/// <param name="Token">The derived bearer token.</param>
public sealed record DealerTokenResponse(string CustomerId, string CustomerName, string Token);
