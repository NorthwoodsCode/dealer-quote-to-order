using System.Diagnostics;
using DealerQuoteToOrder.Api.Erp;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using DealerQuoteToOrder.Api.IntegrationTests.MockErp;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Erp;

public sealed class ErpClientHardeningTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private IErpClient Client()
    {
        factory.ErpDown = false;
        return factory.Services.GetRequiredService<IErpClient>();
    }

    private async Task<string> ConfirmedBatchAsync(IErpClient erp, string reference, int lines)
    {
        string batch = await erp.AddBatchHeadAsync(new ErpBatchHead("HOMETOWN", reference, "PO-H", null, "HOMETOWN-YARD", ErpDefaults.Warehouse, ErpDefaults.Currency), Ct);
        for (int line = 1; line <= lines; line++)
        {
            await erp.AddBatchLineAsync(batch, new ErpBatchLine("LAP-8-PINE", line, "EA", 16.93m, "Lap siding", $"{reference}/{line}"), Ct);
        }

        await erp.ConfirmAsync(batch, Ct);
        return batch;
    }

    [Fact]
    public async Task A_batch_head_reads_back_open_then_confirmed_with_the_order_number()
    {
        IErpClient erp = Client();
        string batch = await erp.AddBatchHeadAsync(new ErpBatchHead("HOMETOWN", "W-000501", "PO-H", null, "HOMETOWN-YARD", "WI1", "USD"), Ct);
        await erp.AddBatchLineAsync(batch, new ErpBatchLine("LAP-8-PINE", 1, "EA", 16.93m, "Lap siding", "W-000501/1"), Ct);

        ErpBatchStatus open = await erp.GetBatchHeadAsync(batch, Ct);
        string order = await erp.ConfirmAsync(batch, Ct);
        ErpBatchStatus confirmed = await erp.GetBatchHeadAsync(batch, Ct);

        open.ShouldBe(new ErpBatchStatus(batch, "05", "W-000501", null));
        open.IsConfirmed.ShouldBeFalse();
        confirmed.ShouldBe(new ErpBatchStatus(batch, "22", "W-000501", order));
        confirmed.IsConfirmed.ShouldBeTrue();
    }

    [Fact]
    public async Task An_unknown_batch_is_a_business_error()
    {
        IErpClient erp = Client();

        ErpBusinessException failure = await Should.ThrowAsync<ErpBusinessException>(() => erp.GetBatchHeadAsync("B999999", Ct));

        failure.Code.ShouldBe("NOT_FOUND");
    }

    [Fact]
    public async Task Batch_heads_are_found_by_the_web_order_reference_newest_first()
    {
        IErpClient erp = Client();
        string older = await ConfirmedBatchAsync(erp, "W-000502", 1);
        string newer = await erp.AddBatchHeadAsync(new ErpBatchHead("HOMETOWN", "W-000502", "PO-H", null, "HOMETOWN-YARD", "WI1", "USD"), Ct);

        IReadOnlyList<ErpBatchStatus> found = await erp.ListBatchHeadsByReferenceAsync("W-000502", Ct);
        IReadOnlyList<ErpBatchStatus> none = await erp.ListBatchHeadsByReferenceAsync("W-000599", Ct);

        found.Select(batch => batch.BatchNumber).ShouldBe([newer, older]);
        found[0].IsConfirmed.ShouldBeFalse();
        found[1].IsConfirmed.ShouldBeTrue();
        none.ShouldBeEmpty();
    }

    [Fact]
    public async Task Batch_lines_come_back_with_the_line_reference_the_Api_sent()
    {
        IErpClient erp = Client();
        string batch = await erp.AddBatchHeadAsync(new ErpBatchHead("HOMETOWN", "W-000503", "PO-H", null, "HOMETOWN-YARD", "WI1", "USD"), Ct);
        await erp.AddBatchLineAsync(batch, new ErpBatchLine("LAP-8-PINE", 4, "EA", 16.93m, "Lap siding", "W-000503/1"), Ct);
        await erp.AddBatchLineAsync(batch, new ErpBatchLine("LAP-8-SLATE", 2, "EA", 17.10m, "Lap siding slate", "W-000503/2"), Ct);

        IReadOnlyList<ErpBatchLineRef> lines = await erp.ListBatchLinesAsync(batch, Ct);

        lines.ShouldBe([new ErpBatchLineRef("1", "LAP-8-PINE", 4, "W-000503/1"), new ErpBatchLineRef("2", "LAP-8-SLATE", 2, "W-000503/2")]);
    }

    [Fact]
    public async Task Chaos_is_read_and_changed_through_the_client_and_reset_clears_it()
    {
        IErpClient erp = Client();
        try
        {
            ChaosSettings changed = await erp.SetChaosAsync(new ChaosSettings(5, null, null, true), Ct);
            ChaosSettings read = await erp.GetChaosAsync(Ct);

            changed.ShouldBe(new ChaosSettings(5, 0d, false, true));
            read.ShouldBe(changed);
        }
        finally
        {
            await erp.ResetAsync(Ct);
        }

        (await erp.GetChaosAsync(Ct)).ShouldBe(new ChaosSettings(0, 0d, false, false));
    }

    [Fact]
    public async Task The_orders_snapshot_lists_batches_and_orders_with_line_references()
    {
        IErpClient erp = Client();
        await erp.ResetAsync(Ct);
        string batch = await ConfirmedBatchAsync(erp, "W-000504", 2);

        ErpOrdersSnapshot snapshot = await erp.GetOrdersSnapshotAsync(Ct);

        ErpSnapshotBatch head = snapshot.Batches.ShouldHaveSingleItem();
        head.Orno.ShouldBe(batch);
        head.Status.ShouldBe("Confirmed");
        head.Cuor.ShouldBe("W-000504");
        head.Lines.Select(line => line.Cuor).ShouldBe(["W-000504/1", "W-000504/2"]);
        ErpSnapshotOrder order = snapshot.Orders.ShouldHaveSingleItem();
        order.BatchOrno.ShouldBe(batch);
        head.ConfirmedOrno.ShouldBe(order.Orno);
    }

    [Fact]
    public async Task A_read_gives_up_inside_its_800_ms_budget_when_the_ERP_is_slow()
    {
        IErpClient erp = Client();
        await erp.GetAvailabilityAsync("LAP-8-PINE", Ct);
        using HttpClient mock = await factory.CreateErpClientAsync();
        await mock.SetChaosAsync(new { latencyMs = 3000 });
        try
        {
            Stopwatch clock = Stopwatch.StartNew();
            await Should.ThrowAsync<ErpUnavailableException>(() => erp.GetAvailabilityAsync("LAP-8-PINE", Ct));
            clock.Stop();

            clock.ElapsedMilliseconds.ShouldBeLessThan(1100);
        }
        finally
        {
            await mock.SetChaosAsync(new { latencyMs = 0 });
            factory.CloseErpBreaker();
        }
    }

    [Fact]
    public async Task A_write_waits_longer_than_a_read_would_and_succeeds_on_a_slow_ERP()
    {
        IErpClient erp = Client();
        await erp.GetAvailabilityAsync("LAP-8-PINE", Ct);
        using HttpClient mock = await factory.CreateErpClientAsync();
        await mock.SetChaosAsync(new { latencyMs = 1000 });
        try
        {
            string batch = await erp.AddBatchHeadAsync(new ErpBatchHead("HOMETOWN", "W-000505", "PO-H", null, "HOMETOWN-YARD", "WI1", "USD"), Ct);

            batch.ShouldStartWith("B");
        }
        finally
        {
            await mock.SetChaosAsync(new { latencyMs = 0 });
        }
    }

    [Fact]
    public async Task Repeated_read_failures_open_the_breaker_and_later_reads_fail_without_reaching_the_ERP()
    {
        IErpClient erp = Client();
        await erp.GetAvailabilityAsync("LAP-8-PINE", Ct);
        factory.ErpDown = true;
        try
        {
            for (int call = 0; call < 3; call++)
            {
                await Should.ThrowAsync<ErpUnavailableException>(() => erp.GetAvailabilityAsync("LAP-8-PINE", Ct));
            }

            factory.ErpRequests.Clear();
            await Should.ThrowAsync<ErpUnavailableException>(() => erp.GetAvailabilityAsync("LAP-8-PINE", Ct));

            factory.ErpRequests.ShouldBeEmpty();
        }
        finally
        {
            factory.ErpDown = false;
        }

        (await erp.GetAvailabilityAsync("LAP-8-PINE", Ct)).ShouldNotBeEmpty();
    }
}
