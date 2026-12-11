using System.Net;
using System.Net.Http.Json;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Carts;

public sealed class CartQuantityCapTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Adding_9999_twice_is_rejected_and_the_cart_keeps_one_line_of_9999()
    {
        using HttpClient client = await factory.SignedInAsync("buyer@hometown.demo");
        await client.EmptyCartAsync();
        await client.AddLineAsync("LAP-8-PINE", qty: 9999);

        using HttpResponseMessage second = await client.PostAsJsonAsync(StorefrontClient.CartLines, new { productId = "LAP-8-PINE", uom = "EA", qty = 9999 }, Ct);

        second.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await second.ReadProblemAsync()).Errors.ShouldNotBeNull()["qty"].ShouldBe(["Quantity in the cart cannot exceed 9999 for one product and unit."]);
        using HttpResponseMessage cart = await client.GetAsync(StorefrontClient.Cart, Ct);
        cart.StatusCode.ShouldBe(HttpStatusCode.OK);
        CartLineDocument line = (await cart.ReadAsync<CartDocument>()).Lines.ShouldHaveSingleItem();
        line.Qty.ShouldBe(9999);
    }
}
