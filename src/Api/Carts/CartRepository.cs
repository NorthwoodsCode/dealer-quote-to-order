using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Domain.Carts;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Carts;

/// <summary>Loads and saves the one cart each customer has.</summary>
public sealed class CartRepository(AppDbContext db, TimeProvider clock)
{
    /// <summary>Gets the customer's cart, creating it empty with the default ship-to on first use.</summary>
    public async Task<CartEntity> GetOrCreateAsync(string customerId, CancellationToken cancellationToken)
    {
        CartEntity? cart = await db.Carts.Include(c => c.Lines).SingleOrDefaultAsync(c => c.CustomerId == customerId, cancellationToken);
        if (cart is not null)
        {
            return cart;
        }

        string shipToId = await db.ShipTos.AsNoTracking()
            .Where(shipTo => shipTo.CustomerId == customerId && shipTo.IsDefault)
            .Select(shipTo => shipTo.Id)
            .SingleAsync(cancellationToken);
        cart = new CartEntity { Id = Guid.NewGuid(), CustomerId = customerId, ShipToId = shipToId, UpdatedAt = clock.GetUtcNow() };
        db.Carts.Add(cart);
        await db.SaveChangesAsync(cancellationToken);
        return cart;
    }

    /// <summary>Builds the Domain cart from its rows, lines in position order.</summary>
    public static Cart ToDomain(CartEntity entity) => new(
        entity.Id,
        entity.CustomerId,
        entity.ShipToId,
        [.. entity.Lines.OrderBy(line => line.Position).Select(line => new CartLine(
            line.Id,
            line.ProductId,
            line.Uom,
            line.Qty,
            line.ConfigurationJson is null ? null : JsonColumns.Read<LineConfiguration>(line.ConfigurationJson)))]);

    /// <summary>
    /// Writes the Domain cart's lines back: removes dropped lines, updates kept ones and adds new ones.
    /// A manual change clears the agent-prepared mark; an agent tool passes <paramref name="agentPrepared"/> to set it.
    /// </summary>
    public async Task SaveAsync(CartEntity entity, Cart cart, CancellationToken cancellationToken, bool agentPrepared = false)
    {
        Dictionary<Guid, CartLineEntity> existing = entity.Lines.ToDictionary(line => line.Id);
        foreach (CartLineEntity dropped in existing.Values.Where(line => cart.Lines.All(candidate => candidate.Id != line.Id)))
        {
            entity.Lines.Remove(dropped);
            db.CartLines.Remove(dropped);
        }

        for (int position = 0; position < cart.Lines.Count; position++)
        {
            CartLine line = cart.Lines[position];
            if (existing.TryGetValue(line.Id, out CartLineEntity? kept))
            {
                kept.Qty = line.Qty;
                kept.Position = position;
                continue;
            }

            entity.Lines.Add(new CartLineEntity
            {
                Id = line.Id,
                CartId = entity.Id,
                ProductId = line.ProductId,
                Uom = line.Uom,
                Qty = line.Qty,
                ConfigurationJson = line.Configuration is null ? null : JsonColumns.Write(line.Configuration),
                Position = position,
            });
        }

        entity.UpdatedAt = clock.GetUtcNow();
        entity.AgentPreparedAt = agentPrepared ? entity.UpdatedAt : null;
        await db.SaveChangesAsync(cancellationToken);
    }
}
