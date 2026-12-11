using DealerQuoteToOrder.Domain.Carts;

namespace DealerQuoteToOrder.Api.Contracts;

/// <summary><c>LineConfiguration</c> in the storefront contract.</summary>
/// <param name="Model">Configurator model id.</param>
/// <param name="Selections">The chosen option values.</param>
/// <param name="Derived">Derived values.</param>
/// <param name="AdderTotal">Sum of the option adders.</param>
/// <param name="LeadTimeDays">Lead time in days.</param>
public sealed record LineConfigurationResponse(
    string Model,
    IReadOnlyDictionary<string, string> Selections,
    IReadOnlyDictionary<string, string> Derived,
    decimal AdderTotal,
    int LeadTimeDays)
{
    /// <summary>Shapes a Domain line configuration for the wire.</summary>
    public static LineConfigurationResponse? From(LineConfiguration? configuration) =>
        configuration is null
            ? null
            : new LineConfigurationResponse(configuration.Model, configuration.Selections, configuration.Derived, configuration.AdderTotal, configuration.LeadTimeDays);
}

/// <summary><c>CartLine</c> in the storefront contract.</summary>
/// <param name="Id">Line id.</param>
/// <param name="ProductId">The SKU.</param>
/// <param name="ProductName">Product name.</param>
/// <param name="Uom">Unit code.</param>
/// <param name="Qty">Quantity.</param>
/// <param name="UnitPrice">Priced on read; absent when the ERP could not price the line.</param>
/// <param name="ExtendedPrice">Line amount; absent when unpriced.</param>
/// <param name="PriceSource"><c>live</c> or <c>stale</c>; absent when unpriced.</param>
/// <param name="Configuration">The configuration of a configured line.</param>
public sealed record CartLineResponse(
    Guid Id,
    string ProductId,
    string ProductName,
    string Uom,
    int Qty,
    decimal? UnitPrice,
    decimal? ExtendedPrice,
    string? PriceSource,
    LineConfigurationResponse? Configuration);

/// <summary><c>Cart</c> in the storefront contract.</summary>
/// <param name="Id">Cart id.</param>
/// <param name="CustomerId">Customer id.</param>
/// <param name="ShipToId">Ship-to id.</param>
/// <param name="Currency">ISO currency code.</param>
/// <param name="Lines">The lines.</param>
/// <param name="Subtotal">Sum of the lines; absent when any line is unpriced.</param>
/// <param name="PriceAsOf">The oldest price time among the lines.</param>
/// <param name="UpdatedAt">When the cart last changed.</param>
/// <param name="AgentPrepared">True when an agent tool last changed the lines.</param>
/// <param name="AgentPreparedAt">When an agent tool last changed the lines.</param>
public sealed record CartResponse(
    Guid Id,
    string CustomerId,
    string ShipToId,
    string Currency,
    IReadOnlyList<CartLineResponse> Lines,
    decimal? Subtotal,
    DateTimeOffset? PriceAsOf,
    DateTimeOffset UpdatedAt,
    bool AgentPrepared,
    DateTimeOffset? AgentPreparedAt);

/// <summary>The configuration part of <c>AddCartLineRequest</c>.</summary>
/// <param name="Model">Configurator model id.</param>
/// <param name="Selections">Option id to chosen value.</param>
public sealed record ConfigurationInput(string? Model, Dictionary<string, string>? Selections);

/// <summary><c>AddCartLineRequest</c> in the storefront contract.</summary>
/// <param name="ProductId">The SKU.</param>
/// <param name="Uom">Unit code.</param>
/// <param name="Qty">Quantity from 1 to 9999.</param>
/// <param name="Configuration">Required for a configurable product.</param>
public sealed record AddCartLineRequest(string? ProductId, string? Uom, int Qty, ConfigurationInput? Configuration);

/// <summary><c>UpdateCartLineRequest</c> in the storefront contract.</summary>
/// <param name="Qty">New quantity from 1 to 9999.</param>
public sealed record UpdateCartLineRequest(int Qty);
