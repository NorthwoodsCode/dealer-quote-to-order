using System.Net;
using System.Net.Http.Json;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Erp;

public sealed class ErpBusinessErrorTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_cart_line_the_ERP_rejects_stays_unpriced_and_the_cart_answers_200()
    {
        using HttpClient client = await factory.SignedInAsync("buyer@hometown.demo");
        await client.EmptyCartAsync();
        await client.AddLineAsync("LAP-8-PINE", qty: 3);
        factory.RejectNextErpCallsWithBusinessError = 1;
        try
        {
            using HttpResponseMessage response = await client.GetAsync(StorefrontClient.Cart, Ct);

            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            CartDocument cart = await response.ReadAsync<CartDocument>();
            cart.Lines.ShouldHaveSingleItem().UnitPrice.ShouldBeNull();
            cart.Subtotal.ShouldBeNull();
        }
        finally
        {
            factory.RejectNextErpCallsWithBusinessError = 0;
        }
    }

    [Fact]
    public async Task Real_time_pricing_names_the_ERP_code_and_message_when_the_ERP_rejects_a_line()
    {
        using HttpClient client = await factory.SignedInAsync("buyer@hometown.demo");
        factory.RejectNextErpCallsWithBusinessError = 1;
        try
        {
            using HttpResponseMessage response = await client.PostAsJsonAsync(
                "/api/v1/realtimepricing",
                new { lines = new[] { new { productId = "LAP-8-PINE", uom = "EA", qty = 2 } } },
                Ct);

            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            Dictionary<string, string[]> errors = (await response.ReadProblemAsync()).Errors.ShouldNotBeNull();
            string message = errors["lines[0].productId"].ShouldHaveSingleItem();
            message.ShouldContain("UNKNOWN_ITEM");
            message.ShouldContain("Item is not known to the ERP.");
        }
        finally
        {
            factory.RejectNextErpCallsWithBusinessError = 0;
        }
    }

    [Fact]
    public async Task Real_time_inventory_names_the_ERP_code_and_message_when_the_ERP_rejects_a_product()
    {
        using HttpClient client = factory.CreateClient();
        await client.PrimeAntiForgeryAsync();
        factory.RejectNextErpCallsWithBusinessError = 1;
        try
        {
            using HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/realtimeinventory", new { productIds = new[] { "LAP-8-PINE" } }, Ct);

            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            Dictionary<string, string[]> errors = (await response.ReadProblemAsync()).Errors.ShouldNotBeNull();
            errors["productIds[0]"].ShouldHaveSingleItem().ShouldContain("UNKNOWN_ITEM");
        }
        finally
        {
            factory.RejectNextErpCallsWithBusinessError = 0;
        }
    }
}
