using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using DealerQuoteToOrder.Api.IntegrationTests.MockErp;
using DealerQuoteToOrder.Api.Outbox;
using DealerQuoteToOrder.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Outbox;

/// <summary>
/// Gate G5: a dispatcher that stops between any two ERP calls, or whose call succeeded at the ERP but whose response was lost,
/// resumes without creating a second batch or a second order.
/// </summary>
public sealed class ResumeAtEveryStepTests : IClassFixture<ApiFactory>
{
    private const string ExecutePrefix = "/M3/m3api-rest/v2/execute/";

    private static readonly string[] CleanRun =
    [
        "OIS100MI/MockLstBatchHeadByRef",
        "OIS100MI/AddBatchHead",
        "OIS100MI/AddBatchLine",
        "OIS100MI/AddBatchLine",
        "OIS100MI/Confirm",
    ];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly ApiFactory factory;

    public ResumeAtEveryStepTests(ApiFactory factory)
    {
        this.factory = factory;
        factory.Dispatcher.Paused = true;
        factory.ClearErpFaults();
    }

    /// <summary>The number of the ERP call after which the dispatcher stops: 0 means before the first call.</summary>
    public static TheoryData<int> CutPoints => new(Enumerable.Range(0, CleanRun.Length));

    /// <summary>The number of the ERP call whose response is lost: 1 is the first call.</summary>
    public static TheoryData<int> LostResponses => new(Enumerable.Range(1, CleanRun.Length));

    private static async Task<DispatchOutcome> DispatchInFreshScopeAsync(ApiFactory host, int outboxId)
    {
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<OutboxDispatcher>().DispatchAsync(outboxId, Ct);
    }

    private async Task<(int OutboxId, string WebOrderNumber)> StoreTwoLineOrderAsync()
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        (_, int outboxId, string webOrderNumber) = await OutboxTestData.StoreAsync(scope, OutboxTestData.Line(1), OutboxTestData.Line(2, "LAP-8-SLATE", 1));
        return (outboxId, webOrderNumber);
    }

    private async Task AssertOneBatchOneOrderWithBothLinesAsync(int outboxId, string webOrderNumber)
    {
        using HttpClient mock = await factory.CreateErpClientAsync();
        OrdersSnapshotDocument snapshot = await mock.GetOrdersAsync();
        BatchDocument batch = snapshot.Batches.Where(candidate => candidate.Cuor == webOrderNumber).ShouldHaveSingleItem();
        ConfirmedOrderDocument confirmed = snapshot.Orders.Where(candidate => candidate.Cuor == webOrderNumber).ShouldHaveSingleItem();
        batch.Lines.Select(line => (line.Ponr, line.Itno, line.Cuor)).ShouldBe([("1", "LAP-8-PINE", $"{webOrderNumber}/1"), ("2", "LAP-8-SLATE", $"{webOrderNumber}/2")]);
        confirmed.Lines.Select(line => (line.Ponr, line.Itno)).ShouldBe([("1", "LAP-8-PINE"), ("2", "LAP-8-SLATE")]);
        confirmed.BatchOrno.ShouldBe(batch.Orno);

        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        OutboxMessageEntity row = await db.Outbox.AsNoTracking().SingleAsync(message => message.Id == outboxId, Ct);
        OrderEntity order = await db.Orders.AsNoTracking().Include(o => o.Lines).SingleAsync(o => o.Id == row.OrderId, Ct);
        row.Status.ShouldBe(OutboxStatus.Done);
        row.Step.ShouldBe(OutboxStep.Confirmed);
        row.ErpBatchNumber.ShouldBe(batch.Orno);
        order.Status.ShouldBe(OrderStatus.Submitted);
        order.ErpBatchNumber.ShouldBe(batch.Orno);
        order.ErpOrderNumber.ShouldBe(confirmed.Orno);
        order.Lines.OrderBy(line => line.LineNumber).Select(line => line.ErpLineNumber).ShouldBe(["1", "2"]);
    }

    [Fact]
    public async Task A_clean_run_makes_exactly_the_calls_the_other_tests_cut_into()
    {
        (int outboxId, string webOrderNumber) = await StoreTwoLineOrderAsync();
        factory.ErpRequests.Clear();

        DispatchOutcome outcome = await DispatchInFreshScopeAsync(factory, outboxId);

        outcome.Status.ShouldBe(OrderStatus.Submitted);
        factory.ErpRequests.Select(path => path[ExecutePrefix.Length..]).ShouldBe(CleanRun);
        await AssertOneBatchOneOrderWithBothLinesAsync(outboxId, webOrderNumber);
    }

    [Theory]
    [MemberData(nameof(CutPoints))]
    public async Task G5_A_dispatcher_that_stops_after_the_given_ERP_call_resumes_without_a_second_batch(int callsThatPass)
    {
        (int outboxId, string webOrderNumber) = await StoreTwoLineOrderAsync();
        factory.ResetErpCalls();
        factory.FailAfterErpCalls = callsThatPass;

        DispatchOutcome stopped = await DispatchInFreshScopeAsync(factory, outboxId);
        factory.ClearErpFaults();
        DispatchOutcome restarted = await DispatchInFreshScopeAsync(factory, outboxId);

        stopped.Status.ShouldBe(OrderStatus.Queued);
        restarted.Status.ShouldBe(OrderStatus.Submitted);
        await AssertOneBatchOneOrderWithBothLinesAsync(outboxId, webOrderNumber);
    }

    [Theory]
    [MemberData(nameof(LostResponses))]
    public async Task G5_A_call_whose_response_was_lost_after_the_ERP_processed_it_is_not_repeated_on_the_restart(int lostCall)
    {
        (int outboxId, string webOrderNumber) = await StoreTwoLineOrderAsync();
        factory.ResetErpCalls();
        factory.LoseResponseOfErpCall = lostCall;

        await DispatchInFreshScopeAsync(factory, outboxId);
        factory.ClearErpFaults();
        DispatchOutcome restarted = await DispatchInFreshScopeAsync(factory, outboxId);

        restarted.Status.ShouldBe(OrderStatus.Submitted);
        await AssertOneBatchOneOrderWithBothLinesAsync(outboxId, webOrderNumber);
    }
}
