namespace DealerQuoteToOrder.Domain.Carts;

/// <summary>The configuration a cart or order line was built from.</summary>
/// <param name="Model">Configurator model id.</param>
/// <param name="Selections">The chosen option values.</param>
/// <param name="Derived">Derived values such as unit size and slab SKU.</param>
/// <param name="AdderTotal">Sum of the price adders in US dollars.</param>
/// <param name="LeadTimeDays">Lead time in days.</param>
public sealed record LineConfiguration(
    string Model,
    IReadOnlyDictionary<string, string> Selections,
    IReadOnlyDictionary<string, string> Derived,
    decimal AdderTotal,
    int LeadTimeDays);

/// <summary>One line of a cart.</summary>
/// <param name="Id">Line id.</param>
/// <param name="ProductId">Product item number.</param>
/// <param name="Uom">Unit of measure code.</param>
/// <param name="Qty">Quantity in that unit.</param>
/// <param name="Configuration">The configuration, for a configured line.</param>
public sealed record CartLine(Guid Id, string ProductId, string Uom, int Qty, LineConfiguration? Configuration);

/// <summary>A buyer's cart. Every operation returns a new cart.</summary>
/// <param name="Id">Cart id.</param>
/// <param name="CustomerId">Customer code.</param>
/// <param name="ShipToId">Ship-to the cart is for.</param>
/// <param name="Lines">The lines in the order they were added.</param>
public sealed record Cart(Guid Id, string CustomerId, string ShipToId, IReadOnlyList<CartLine> Lines)
{
    /// <summary>Gets a value indicating whether the cart has no lines.</summary>
    public bool IsEmpty => Lines.Count == 0;

    /// <summary>Adds a line. A plain line merges into a plain line of the same product and unit; a configured line is always appended.</summary>
    /// <param name="line">The line to add.</param>
    /// <returns>The new cart.</returns>
    public Cart Add(CartLine line)
    {
        ArgumentNullException.ThrowIfNull(line);

        if (line.Configuration is null)
        {
            CartLine? existing = Lines.FirstOrDefault(candidate =>
                candidate.Configuration is null && candidate.ProductId == line.ProductId && candidate.Uom == line.Uom);
            if (existing is not null)
            {
                return this with { Lines = [.. Lines.Select(candidate => candidate == existing ? existing with { Qty = existing.Qty + line.Qty } : candidate)] };
            }
        }

        return this with { Lines = [.. Lines, line] };
    }

    /// <summary>Sets the quantity of a line.</summary>
    /// <param name="lineId">The line to change.</param>
    /// <param name="qty">The new quantity, at least 1.</param>
    /// <returns>The new cart.</returns>
    /// <exception cref="KeyNotFoundException">There is no such line.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="qty"/> is below 1.</exception>
    public Cart ChangeQty(Guid lineId, int qty)
    {
        if (!Lines.Any(line => line.Id == lineId))
        {
            throw new KeyNotFoundException($"Cart line '{lineId}' does not exist.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(qty, 1);
        return this with { Lines = [.. Lines.Select(line => line.Id == lineId ? line with { Qty = qty } : line)] };
    }

    /// <summary>Removes a line; an unknown id changes nothing.</summary>
    /// <param name="lineId">The line to remove.</param>
    /// <returns>The new cart.</returns>
    public Cart Remove(Guid lineId) => this with { Lines = [.. Lines.Where(line => line.Id != lineId)] };
}
