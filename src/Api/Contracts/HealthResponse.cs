namespace DealerQuoteToOrder.Api.Contracts;

/// <summary><c>Health</c> in the storefront contract.</summary>
/// <param name="Status">Always <c>ok</c> on a 200.</param>
/// <param name="Service">Always <c>api</c>.</param>
/// <param name="Version">Informational assembly version.</param>
/// <param name="Database">Always <c>ok</c> on a 200.</param>
/// <param name="Time">Server time.</param>
public sealed record HealthResponse(string Status, string Service, string Version, string Database, DateTimeOffset Time);
