namespace DealerQuoteToOrder.Domain.Settings;

/// <summary>Who may see prices and add to cart.</summary>
public enum StorefrontAccess
{
    /// <summary>Signed-out visitors browse the catalog but see no prices and cannot add to cart.</summary>
    SignInRequiredToAddToCartOrSeePrices,

    /// <summary>Everyone sees prices and can add to cart.</summary>
    NoSignInRequired,
}
