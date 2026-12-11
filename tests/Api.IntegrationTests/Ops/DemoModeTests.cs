using System.Net;
using System.Net.Http.Json;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Ops;

public sealed class DemoModeTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Uri Route = new("/api/v1/ops/demo-mode", UriKind.Relative);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Pre_fix_mode_starts_off_can_be_switched_on_and_off_and_reads_back()
    {
        using HttpClient ops = await factory.SignedInOpsAsync();
        try
        {
            using HttpResponseMessage initial = await ops.GetAsync(Route, Ct);
            using HttpResponseMessage on = await ops.PutAsJsonAsync(Route, new { naiveRetry = true }, Ct);
            using HttpResponseMessage read = await ops.GetAsync(Route, Ct);
            using HttpResponseMessage off = await ops.PutAsJsonAsync(Route, new { naiveRetry = false }, Ct);

            (await initial.ReadAsync<DemoModeDocument>()).NaiveRetry.ShouldBeFalse();
            (await on.ReadAsync<DemoModeDocument>()).NaiveRetry.ShouldBeTrue();
            (await read.ReadAsync<DemoModeDocument>()).NaiveRetry.ShouldBeTrue();
            (await off.ReadAsync<DemoModeDocument>()).NaiveRetry.ShouldBeFalse();
        }
        finally
        {
            using HttpResponseMessage restore = await ops.PutAsJsonAsync(Route, new { naiveRetry = false }, Ct);
        }
    }

    [Fact]
    public async Task A_body_without_naiveRetry_is_a_400()
    {
        using HttpClient ops = await factory.SignedInOpsAsync();

        using HttpResponseMessage response = await ops.PutAsJsonAsync(Route, new { }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadProblemAsync()).Errors.ShouldNotBeNull().ShouldContainKey("naiveRetry");
    }

    [Fact]
    public async Task The_configured_starting_value_is_Demo_NaiveRetry()
    {
        using Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<ApiAssembly> host = factory.WithSettings(("Demo:NaiveRetry", "true"));
        using HttpClient ops = host.CreateClient();
        using HttpResponseMessage signIn = await ops.SignInAsync("ops@northwoods.demo");
        signIn.StatusCode.ShouldBe(HttpStatusCode.Created);

        using HttpResponseMessage response = await ops.GetAsync(Route, Ct);

        (await response.ReadAsync<DemoModeDocument>()).NaiveRetry.ShouldBeTrue();
    }
}
