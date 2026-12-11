using DealerQuoteToOrder.Api.Outbox;
using DealerQuoteToOrder.Domain.Handlers;
using DealerQuoteToOrder.Domain.Orders;

namespace DealerQuoteToOrder.Api.Handlers;

/// <summary>Dependency-injection registration for the order submission chain.</summary>
public static class HandlerRegistration
{
    /// <summary>Registers the five base handlers as transient, so every request builds a fresh chain, and the outbox dispatcher.</summary>
    public static IServiceCollection AddOrderPipeline(this IServiceCollection services)
    {
        services.AddTransient<IHandler<SubmitOrderParameter, SubmitOrderResult>, ValidateCart>();
        services.AddTransient<IHandler<SubmitOrderParameter, SubmitOrderResult>, RepriceFromErp>();
        services.AddTransient<IHandler<SubmitOrderParameter, SubmitOrderResult>, ApplyPoRules>();
        services.AddTransient<IHandler<SubmitOrderParameter, SubmitOrderResult>, PersistOrder>();
        services.AddTransient<IHandler<SubmitOrderParameter, SubmitOrderResult>, EnqueueOutbox>();
        services.AddScoped<OutboxDispatcher>();
        return services;
    }
}
