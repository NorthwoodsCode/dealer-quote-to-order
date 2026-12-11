namespace DealerQuoteToOrder.Domain.Users;

/// <summary>What a demo user may do.</summary>
public enum UserRole
{
    /// <summary>Buys for one customer: browse, price, cart, order.</summary>
    Buyer,

    /// <summary>Runs the ops console: integration log, chaos, reset. Not tied to a customer.</summary>
    Ops,
}
