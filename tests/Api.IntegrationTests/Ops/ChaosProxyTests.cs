using System.Net;
using System.Net.Http.Json;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using DealerQuoteToOrder.Api.IntegrationTests.MockErp;

namespace DealerQuoteToOrder.Api.IntegrationTests.Ops;

public sealed class ChaosProxyTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Uri Route = new("/api/v1/ops/chaos", UriKind.Relative);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<HttpClient> OpsAsync()
    {
        factory.ErpDown = false;
        using HttpClient mock = await factory.CreateErpClientAsync();
        using HttpResponseMessage reset = await mock.PostResetAsync();
        reset.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await factory.SignedInOpsAsync();
    }

    [Fact]
    public async Task The_chaos_settings_are_read_and_changed_through_the_Api_and_land_in_the_mock()
    {
        using HttpClient ops = await OpsAsync();
        using HttpClient mock = await factory.CreateErpClientAsync();

        using HttpResponseMessage first = await ops.PutAsJsonAsync(Route, new { latencyMs = 15, timeoutAfterCommit = true }, Ct);
        using HttpResponseMessage second = await ops.PutAsJsonAsync(Route, new { errorRate = 0.5 }, Ct);
        using HttpResponseMessage read = await ops.GetAsync(Route, Ct);

        (await first.ReadAsync<ChaosDocument>()).ShouldBe(new ChaosDocument(15, 0d, false, true));
        (await second.ReadAsync<ChaosDocument>()).ShouldBe(new ChaosDocument(15, 0.5d, false, true));
        (await read.ReadAsync<ChaosDocument>()).ShouldBe(new ChaosDocument(15, 0.5d, false, true));
        (await mock.GetChaosAsync()).ShouldBe(new ChaosDocument(15, 0.5d, false, true));
        using HttpResponseMessage clear = await ops.PutAsJsonAsync(Route, new { latencyMs = 0, errorRate = 0.0, timeoutAfterCommit = false }, Ct);
        (await clear.ReadAsync<ChaosDocument>()).ShouldBe(new ChaosDocument(0, 0d, false, false));
    }

    [Theory]
    [InlineData("""{"latencyMs":-5}""", "latencyMs")]
    [InlineData("""{"latencyMs":60001}""", "latencyMs")]
    [InlineData("""{"errorRate":2}""", "errorRate")]
    public async Task A_value_out_of_range_is_a_400_on_that_field_and_changes_nothing(string body, string field)
    {
        using HttpClient ops = await OpsAsync();
        using HttpClient mock = await factory.CreateErpClientAsync();
        using StringContent content = new(body, System.Text.Encoding.UTF8, "application/json");

        using HttpResponseMessage response = await ops.PutAsync(Route, content, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadProblemAsync()).Errors.ShouldNotBeNull().ShouldContainKey(field);
        (await mock.GetChaosAsync()).ShouldBe(new ChaosDocument(0, 0d, false, false));
    }

    [Fact]
    public async Task With_the_mock_unreachable_both_routes_answer_503_ErpUnavailable()
    {
        using HttpClient ops = await OpsAsync();
        factory.ErpDown = true;
        try
        {
            using HttpResponseMessage read = await ops.GetAsync(Route, Ct);
            using HttpResponseMessage write = await ops.PutAsJsonAsync(Route, new { latencyMs = 1 }, Ct);

            read.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            (await read.ReadProblemAsync()).Title.ShouldBe("ERP unavailable");
            write.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            await write.ReadProblemAsync();
        }
        finally
        {
            factory.ErpDown = false;
        }
    }
}
