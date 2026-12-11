namespace DealerQuoteToOrder.Api.Data.Entities;

/// <summary>A customer's cart; there is one per customer.</summary>
public sealed class CartEntity
{
    /// <summary>Cart id.</summary>
    public required Guid Id { get; init; }

    /// <summary>Owning customer id; unique.</summary>
    public required string CustomerId { get; init; }

    /// <summary>Ship-to the cart is for.</summary>
    public required string ShipToId { get; set; }

    /// <summary>When the cart last changed.</summary>
    public required DateTimeOffset UpdatedAt { get; set; }

    /// <summary>When an agent tool last changed the lines; null after a manual change, a submit or a reset.</summary>
    public DateTimeOffset? AgentPreparedAt { get; set; }

    /// <summary>The lines of the cart.</summary>
    public List<CartLineEntity> Lines { get; init; } = [];
}
