using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Endpoints;

/// <summary>Builds the <c>Session</c> document for a user, resolving the customer and its default ship-to.</summary>
public static class SessionPresenter
{
    /// <summary>Loads the user's customer and default ship-to and shapes the response.</summary>
    public static async Task<SessionResponse> PresentAsync(AppDbContext db, DemoUserEntity user, CancellationToken cancellationToken)
    {
        SessionUser sessionUser = new(user.Email, user.DisplayName, user.Role);
        if (user.CustomerId is null)
        {
            return new SessionResponse(sessionUser, Customer: null, ShipTo: null);
        }

        CustomerEntity customer = await db.Customers.AsNoTracking()
            .Include(c => c.ShipTos)
            .SingleAsync(c => c.Id == user.CustomerId, cancellationToken);
        ShipToEntity defaultShipTo = customer.ShipTos.Single(shipTo => shipTo.IsDefault);
        return new SessionResponse(
            sessionUser,
            new NamedReference(customer.Id, customer.Name),
            new NamedReference(defaultShipTo.Id, defaultShipTo.Name));
    }
}
