namespace DealerQuoteToOrder.Domain.Inventory;

/// <summary>A distribution center that holds stock.</summary>
/// <param name="Id">Three-character warehouse code, for example <c>WI1</c>.</param>
/// <param name="Name">Display name.</param>
/// <param name="City">City.</param>
/// <param name="State">Two-letter state code.</param>
public sealed record Warehouse(string Id, string Name, string City, string State);
