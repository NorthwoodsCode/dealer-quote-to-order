using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using DealerQuoteToOrder.Api.Erp;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using DealerQuoteToOrder.Api.IntegrationTests.MockErp;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Ops;

/// <summary>What the demo reset does beyond the seed: chaos, pre-fix mode, the integration log, the breaker and the cache pre-warm.</summary>
public sealed class ResetExtensionTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Uri Reset = new("/api/v1/ops/reset", UriKind.Relative);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Reset_clears_chaos_and_the_log_restores_pre_fix_mode_closes_the_breaker_and_pre_warms_both_caches_in_under_five_seconds()
    {
        factory.ErpDown = false;
        using HttpClient ops = await factory.SignedInOpsAsync();
        using HttpClient mock = await factory.CreateErpClientAsync();
        IErpClient erp = factory.Services.GetRequiredService<IErpClient>();
        await erp.GetAvailabilityAsync("LAP-8-PINE", Ct);
        using HttpResponseMessage naive = await ops.PutAsJsonAsync(new Uri("/api/v1/ops/demo-mode", UriKind.Relative), new { naiveRetry = true }, Ct);
        naive.StatusCode.ShouldBe(HttpStatusCode.OK);
        await mock.SetChaosAsync(new { latencyMs = 5, errorRate = 0.0, down = true, timeoutAfterCommit = true });
        for (int call = 0; call < 3; call++)
        {
            await Should.ThrowAsync<ErpUnavailableException>(() => erp.GetAvailabilityAsync("LAP-8-PINE", Ct));
        }

        Stopwatch clock = Stopwatch.StartNew();
        using HttpResponseMessage reset = await ops.PostAsync(Reset, content: null, Ct);
        clock.Stop();

        reset.StatusCode.ShouldBe(HttpStatusCode.OK);
        ResetResultDocument result = await reset.ReadAsync<ResetResultDocument>();
        clock.ElapsedMilliseconds.ShouldBeLessThan(5000);
        result.Counts["priceCache"].ShouldBe(122);
        result.Counts["inventoryCache"].ShouldBe(61);
        (await mock.GetChaosAsync()).ShouldBe(new ChaosDocument(0, 0d, false, false));
        using HttpResponseMessage demo = await ops.GetAsync(new Uri("/api/v1/ops/demo-mode", UriKind.Relative), Ct);
        (await demo.ReadAsync<DemoModeDocument>()).NaiveRetry.ShouldBeFalse();
        using HttpResponseMessage log = await ops.GetAsync(new Uri("/api/v1/ops/integration-log", UriKind.Relative), Ct);
        (await log.ReadAsync<List<IntegrationLogEntryDocument>>()).ShouldBeEmpty();
        (await erp.GetAvailabilityAsync("LAP-8-PINE", Ct)).ShouldNotBeEmpty();
    }

    [Fact]
    public async Task Every_warmed_price_is_served_as_stale_when_the_ERP_then_goes_down()
    {
        using HttpClient ops = await factory.SignedInOpsAsync();
        using HttpResponseMessage reset = await ops.PostAsync(Reset, content: null, Ct);
        reset.StatusCode.ShouldBe(HttpStatusCode.OK);
        using HttpClient buyer = await factory.SignedInAsync("buyer@hometown.demo");
        factory.ErpDown = true;
        try
        {
            using HttpResponseMessage response = await buyer.PostAsJsonAsync(
                new Uri("/api/v1/realtimepricing", UriKind.Relative),
                new { lines = new[] { new { productId = "ENTRY-DOOR-SYS", uom = "EA", qty = 1 }, new { productId = "LAP-8-PINE", uom = "EA", qty = 1 } } },
                Ct);

            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await response.ReadAsync<PricingResponseDocument>()).Results.ShouldAllBe(result => result.Source == "stale");
        }
        finally
        {
            factory.ErpDown = false;
        }
    }
}
