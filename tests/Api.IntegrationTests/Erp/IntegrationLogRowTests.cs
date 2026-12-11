using System.Diagnostics;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Api.Erp;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using DealerQuoteToOrder.Api.IntegrationTests.MockErp;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Erp;

/// <summary>What the ERP client's log handler records for each kind of attempt.</summary>
public sealed class IntegrationLogRowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<List<IntegrationLogEntity>> RowsAsync(Activity activity)
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        string traceId = activity.TraceId.ToString();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().IntegrationLog.AsNoTracking()
            .Where(row => row.TraceId == traceId).OrderBy(row => row.Id).ToListAsync(Ct);
    }

    private static Activity Begin()
    {
        Activity activity = new("test.erp-call");
        activity.AddBaggage(IntegrationLogHandler.OrderBaggage, "W-000321");
        return activity.Start();
    }

    private IErpClient Client()
    {
        factory.ErpDown = false;
        return factory.Services.GetRequiredService<IErpClient>();
    }

    [Fact]
    public async Task A_successful_call_is_one_ok_row_with_program_transaction_path_trace_and_order()
    {
        IErpClient erp = Client();
        using Activity activity = Begin();

        await erp.GetAvailabilityAsync("LAP-8-PINE", Ct);

        IntegrationLogEntity row = (await RowsAsync(activity)).Single(candidate => candidate.Program != "oauth");
        row.Direction.ShouldBe("api-to-erp");
        row.Program.ShouldBe("MockInventoryMI");
        row.Transaction.ShouldBe("MockGetAvailability");
        row.Path.ShouldBe("/M3/m3api-rest/v2/execute/MockInventoryMI/MockGetAvailability");
        row.StatusCode.ShouldBe(200);
        row.Outcome.ShouldBe("ok");
        row.ErrorCode.ShouldBeNull();
        row.TraceId.ShouldBe(activity.TraceId.ToString());
        row.SpanId.ShouldNotBeNullOrWhiteSpace();
        row.WebOrderNumber.ShouldBe("W-000321");
        row.DurationMs.ShouldBeGreaterThanOrEqualTo(0);
    }

    [Fact]
    public async Task A_business_error_is_an_error_row_with_the_ERP_error_code()
    {
        IErpClient erp = Client();
        using Activity activity = Begin();

        await Should.ThrowAsync<ErpBusinessException>(() => erp.GetPriceAsync("HOMETOWN", "NOPE", "EA", 1, Ct));

        IntegrationLogEntity row = (await RowsAsync(activity)).Single(candidate => candidate.Program != "oauth");
        row.Outcome.ShouldBe("error");
        row.ErrorCode.ShouldBe("UNKNOWN_ITEM");
        row.StatusCode.ShouldBe(200);
        row.Detail.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task A_transport_failure_is_one_unavailable_row_per_attempt_without_a_status()
    {
        IErpClient erp = Client();
        await erp.GetAvailabilityAsync("LAP-8-PINE", Ct);
        using Activity activity = Begin();
        factory.ErpDown = true;
        try
        {
            await Should.ThrowAsync<ErpUnavailableException>(() => erp.GetAvailabilityAsync("LAP-8-PINE", Ct));
        }
        finally
        {
            factory.ErpDown = false;
        }

        List<IntegrationLogEntity> rows = [.. (await RowsAsync(activity)).Where(candidate => candidate.Program != "oauth")];
        rows.Count.ShouldBe(3);
        rows.ShouldAllBe(row => row.Outcome == "unavailable" && row.StatusCode == null && row.Transaction == "MockGetAvailability");
    }

    [Fact]
    public async Task An_HTTP_failure_status_is_an_unavailable_row_with_the_status()
    {
        IErpClient erp = Client();
        await erp.GetAvailabilityAsync("LAP-8-PINE", Ct);
        using HttpClient mock = await factory.CreateErpClientAsync();
        await mock.SetChaosAsync(new { down = true });
        using Activity activity = Begin();
        try
        {
            await Should.ThrowAsync<ErpUnavailableException>(() => erp.GetAvailabilityAsync("LAP-8-PINE", Ct));
        }
        finally
        {
            await mock.SetChaosAsync(new { down = false });
            factory.CloseErpBreaker();
        }

        List<IntegrationLogEntity> rows = [.. (await RowsAsync(activity)).Where(candidate => candidate.Program != "oauth")];
        rows.ShouldNotBeEmpty();
        rows.ShouldAllBe(row => row.Outcome == "unavailable" && row.StatusCode == 503);
    }

    [Fact]
    public async Task An_attempt_the_pipeline_cancels_is_a_timeout_row()
    {
        IErpClient erp = Client();
        await erp.GetAvailabilityAsync("LAP-8-PINE", Ct);
        using HttpClient mock = await factory.CreateErpClientAsync();
        await mock.SetChaosAsync(new { latencyMs = 3000 });
        using Activity activity = Begin();
        try
        {
            await Should.ThrowAsync<ErpUnavailableException>(() => erp.GetAvailabilityAsync("LAP-8-PINE", Ct));
        }
        finally
        {
            await mock.SetChaosAsync(new { latencyMs = 0 });
            factory.CloseErpBreaker();
        }

        List<IntegrationLogEntity> rows = [.. (await RowsAsync(activity)).Where(candidate => candidate.Program != "oauth")];
        rows.Count.ShouldBeGreaterThanOrEqualTo(2);
        rows.ShouldAllBe(row => row.Outcome == "timeout" && row.StatusCode == null);
    }

    [Fact]
    public async Task The_token_call_is_logged_as_oauth_token_and_no_row_holds_a_secret_or_a_query()
    {
        factory.ErpDown = false;
        using Activity activity = Begin();
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        ErpTokenProvider tokens = scope.ServiceProvider.GetRequiredService<ErpTokenProvider>();
        string stale = await tokens.GetTokenAsync(Ct);
        await tokens.InvalidateAsync(stale, Ct);

        string fresh = await tokens.GetTokenAsync(Ct);

        IntegrationLogEntity row = (await RowsAsync(activity)).ShouldHaveSingleItem();
        row.Program.ShouldBe("oauth");
        row.Transaction.ShouldBe("token");
        row.Path.ShouldBe("/oauth/token");
        row.Outcome.ShouldBe("ok");
        row.Path.ShouldNotContain('?');
        foreach (string secret in new[] { fresh, MockErpFactory.ClientSecret, MockErpFactory.ServicePassword })
        {
            $"{row.Path}{row.Detail}{row.ErrorCode}".ShouldNotContain(secret);
        }
    }
}
