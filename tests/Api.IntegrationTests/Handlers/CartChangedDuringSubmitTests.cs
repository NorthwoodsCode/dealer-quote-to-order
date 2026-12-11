using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using DealerQuoteToOrder.Domain.Carts;
using DealerQuoteToOrder.Domain.Handlers;
using DealerQuoteToOrder.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Handlers;

/// <summary>Chain-dependent: runs the order chain and stays red until the hand-written chain stubs are implemented.</summary>
public sealed class CartChangedDuringSubmitTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_cart_line_removed_after_the_parameter_was_built_fails_the_chain_without_persisting_an_order()
    {
        using HttpClient client = await factory.SignedInAsync("buyer@hometown.demo");
        await client.EmptyCartAsync();
        CartLineDocument first = await client.AddLineAsync("LAP-8-PINE", qty: 2);
        CartLineDocument second = await client.AddLineAsync("LAP-8-SLATE", qty: 1);
        using HttpResponseMessage cartResponse = await client.GetAsync(StorefrontClient.Cart, Ct);
        CartDocument cart = await cartResponse.ReadAsync<CartDocument>();
        SubmitOrderParameter parameter = new(
            new Cart(cart.Id, cart.CustomerId, cart.ShipToId, [new CartLine(first.Id, first.ProductId, first.Uom, first.Qty, null), new CartLine(second.Id, second.ProductId, second.Uom, second.Qty, null)]),
            OrderSource.Web,
            "changed-" + Guid.NewGuid().ToString("N"),
            "PO-CHG-1",
            null,
            null,
            cart.CustomerId,
            cart.ShipToId,
            "buyer@hometown.demo");

        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.CartLines.Where(line => line.Id == second.Id).ExecuteDeleteAsync(Ct);
        List<IHandler<SubmitOrderParameter, SubmitOrderResult>> handlers = [.. scope.ServiceProvider.GetServices<IHandler<SubmitOrderParameter, SubmitOrderResult>>()];

        SubmitOrderResult result = await HandlerChainBuilder.Build(handlers).ExecuteAsync(parameter, new SubmitOrderResult(), Ct);

        result.Errors.ShouldBe(["cart: The cart changed while the order was being submitted. Review it and submit again."]);
        result.Order.ShouldBeNull();
        (await db.Orders.AnyAsync(order => order.PoNumber == "PO-CHG-1", Ct)).ShouldBeFalse();
        (await db.CartLines.CountAsync(line => line.Id == first.Id, Ct)).ShouldBe(1);
    }
}
