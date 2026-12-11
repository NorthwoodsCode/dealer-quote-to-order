using System.Net;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Storefront;

public sealed class SettingsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Settings_match_the_seed_and_need_no_sign_in()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(new Uri("/api/v1/settings", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        SettingsDocument settings = await response.ReadAsync<SettingsDocument>();
        settings.ShouldBe(new SettingsDocument(
            RealTimePricing: true,
            RealTimeInventory: true,
            StorefrontAccess: "SignInRequiredToAddToCartOrSeePrices",
            EnableWebMcpTools: false,
            Brand: "Northwoods Demo Supply",
            DemoBadge: "Demo: fictional company and data"));
    }
}
