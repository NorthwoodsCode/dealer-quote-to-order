using System.Net;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Orders;

/// <summary>Chain-dependent: these run the order chain and stay red until the hand-written chain stubs are implemented.</summary>
public sealed class SubmitErpRejectionTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_line_the_ERP_rejects_with_a_business_error_makes_the_submit_a_400_on_cart_and_stores_nothing()
    {
        using HttpClient client = await factory.SignedInAsync("buyer@hometown.demo");
        await client.EmptyCartAsync();
        await client.AddLineAsync("LAP-8-PINE", qty: 2);
        factory.RejectNextErpCallsWithBusinessError = 1;
        try
        {
            using HttpResponseMessage response = await client.SubmitAsync("reject-key-0001", new { poNumber = "PO-REJ-1" });

            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            Dictionary<string, string[]> errors = (await response.ReadProblemAsync()).Errors.ShouldNotBeNull();
            errors["cart"].ShouldHaveSingleItem().ShouldBe("LAP-8-PINE cannot be priced by the ERP: Item is not known to the ERP.");
        }
        finally
        {
            factory.RejectNextErpCallsWithBusinessError = 0;
        }

        using HttpResponseMessage list = await client.GetAsync(StorefrontClient.Orders, Ct);
        (await list.ReadAsync<List<OrderSummaryDocument>>()).ShouldNotContain(summary => summary.PoNumber == "PO-REJ-1");
    }
}
