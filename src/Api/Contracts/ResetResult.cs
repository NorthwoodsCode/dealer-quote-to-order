namespace DealerQuoteToOrder.Api.Contracts;

/// <summary><c>ResetResult</c> in the storefront contract.</summary>
/// <param name="ResetAt">When the reseed finished.</param>
/// <param name="DurationMs">Wall-clock duration of the wipe and reseed.</param>
/// <param name="Counts">Rows present after the reseed, by table.</param>
public sealed record ResetResult(DateTimeOffset ResetAt, int DurationMs, IReadOnlyDictionary<string, int> Counts);
