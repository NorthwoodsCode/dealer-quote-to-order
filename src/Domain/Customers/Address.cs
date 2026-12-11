namespace DealerQuoteToOrder.Domain.Customers;

/// <summary>A postal address. All addresses in the demo are synthetic.</summary>
/// <param name="Line1">Street line.</param>
/// <param name="City">City.</param>
/// <param name="State">Two-letter state code.</param>
/// <param name="PostalCode">Postal code.</param>
/// <param name="Country">ISO 3166-1 alpha-2 country code.</param>
public sealed record Address(string Line1, string City, string State, string PostalCode, string Country = "US");
