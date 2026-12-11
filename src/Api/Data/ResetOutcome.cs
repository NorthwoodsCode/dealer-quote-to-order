namespace DealerQuoteToOrder.Api.Data;

/// <summary>Result of a demo reset.</summary>
/// <param name="ResetAt">When the reseed finished.</param>
/// <param name="DurationMs">Wall-clock duration of the wipe and reseed.</param>
/// <param name="Counts">Rows present after the reseed, by table.</param>
public sealed record ResetOutcome(DateTimeOffset ResetAt, int DurationMs, IReadOnlyDictionary<string, int> Counts);
