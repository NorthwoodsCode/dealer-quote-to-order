using System.Net;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using DealerQuoteToOrder.Api.IntegrationTests.MockErp;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Outbox;

/// <summary>Gate G4: after the maximum number of attempts the order is dead-lettered, and a manual retry succeeds once the ERP is back.</summary>
public sealed class DeadLetterTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Uri Retry(int id) => new($"/api/v1/ops/outbox/{id}/retry", UriKind.Relative);

    private static async Task<OutboxEntryDocument> OutboxEntryAsync(HttpClient ops, string webOrderNumber)
    {
        using HttpResponseMessage response = await ops.GetAsync(new Uri("/api/v1/ops/outbox", UriKind.Relative), Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.ReadAsync<List<OutboxEntryDocument>>()).Single(entry => entry.WebOrderNumber == webOrderNumber);
    }

    private async Task<(HttpClient Buyer, OrderSubmittedDocument Submitted)> SubmitWhileTheERPIsDownAsync(string key, int qty)
    {
        HttpClient buyer = await factory.SignedInAsync("buyer@hometown.demo");
        await buyer.AddLineAsync("LAP-8-PINE", qty: qty);
        using HttpResponseMessage warm = await buyer.GetAsync(StorefrontClient.Cart, Ct);
        warm.StatusCode.ShouldBe(HttpStatusCode.OK);
        factory.ErpDown = true;
        try
        {
            return (buyer, await buyer.SubmitOkAsync(key, new { poNumber = "PO-DEAD" }));
        }
        catch
        {
            factory.ErpDown = false;
            throw;
        }
    }

    [Fact]
    public async Task G4_After_the_maximum_attempts_the_row_is_Failed_and_the_order_DeadLettered_and_a_retry_succeeds_once_the_ERP_is_back()
    {
        using HttpClient ops = await factory.SignedInOpsAsync();
        (HttpClient buyer, OrderSubmittedDocument submitted) = await SubmitWhileTheERPIsDownAsync("dead-key-0001", 5);
        using (buyer)
        {
            OrderDocument dead = await buyer.WaitForOrderAsync(submitted.WebOrderNumber, "DeadLettered");
            OutboxEntryDocument failed = await OutboxEntryAsync(ops, submitted.WebOrderNumber);

            failed.Status.ShouldBe("Failed");
            failed.OrderStatus.ShouldBe("DeadLettered");
            failed.Attempts.ShouldBe(3);
            failed.MaxAttempts.ShouldBe(3);
            failed.LastError.ShouldNotBeNullOrWhiteSpace();
            failed.TraceId.ShouldNotBeNullOrWhiteSpace();
            dead.Timeline.Select(step => step.Step).ShouldBe(["Queued", "DispatchPending", "DispatchPending", "DeadLettered"]);
            dead.Timeline[^1].Message.ShouldStartWith("Gave up after 3 attempts");

            factory.ErpDown = false;
            using HttpResponseMessage retried = await ops.PostAsync(Retry(failed.Id), content: null, Ct);

            retried.StatusCode.ShouldBe(HttpStatusCode.OK);
            OutboxEntryDocument queued = await retried.ReadAsync<OutboxEntryDocument>();
            queued.Attempts.ShouldBe(0);
            queued.Id.ShouldBe(failed.Id);
            OrderDocument order = await buyer.WaitForOrderAsync(submitted.WebOrderNumber, "Submitted");
            order.Timeline.Select(step => step.Step).ShouldContain("RetryRequested");
            order.ErpOrderNumber.ShouldNotBeNullOrWhiteSpace();
            using HttpClient erp = await factory.CreateErpClientAsync();
            (await erp.GetOrdersAsync()).Orders.Count(candidate => candidate.Cuor == submitted.WebOrderNumber).ShouldBe(1);
            (await OutboxEntryAsync(ops, submitted.WebOrderNumber)).Status.ShouldBe("Done");
        }
    }

    [Fact]
    public async Task A_row_that_is_Done_cannot_be_retried_and_an_unknown_row_is_404()
    {
        using HttpClient buyer = await factory.SignedInAsync("buyer@hometown.demo");
        await buyer.AddLineAsync("LAP-8-PINE", qty: 1);
        OrderSubmittedDocument submitted = await buyer.SubmitOkAsync("dead-key-0002", new { poNumber = "PO-DONE" });
        await buyer.WaitForOrderAsync(submitted.WebOrderNumber, "Submitted");
        using HttpClient ops = await factory.SignedInOpsAsync();
        OutboxEntryDocument done = await OutboxEntryAsync(ops, submitted.WebOrderNumber);

        using HttpResponseMessage conflict = await ops.PostAsync(Retry(done.Id), content: null, Ct);
        using HttpResponseMessage unknown = await ops.PostAsync(Retry(987_654), content: null, Ct);

        done.Status.ShouldBe("Done");
        conflict.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await conflict.ReadProblemAsync();
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await unknown.ReadProblemAsync();
    }

    [Fact]
    public async Task The_dead_letter_view_lists_failed_rows_only_and_rejects_an_unknown_status()
    {
        using HttpClient ops = await factory.SignedInOpsAsync();
        (HttpClient buyer, OrderSubmittedDocument submitted) = await SubmitWhileTheERPIsDownAsync("dead-key-0003", 6);
        using (buyer)
        {
            await buyer.WaitForOrderAsync(submitted.WebOrderNumber, "DeadLettered");
            factory.ErpDown = false;

            using HttpResponseMessage failed = await ops.GetAsync(new Uri("/api/v1/ops/outbox?status=Failed", UriKind.Relative), Ct);
            using HttpResponseMessage bad = await ops.GetAsync(new Uri("/api/v1/ops/outbox?status=Lost", UriKind.Relative), Ct);

            List<OutboxEntryDocument> rows = await failed.ReadAsync<List<OutboxEntryDocument>>();
            rows.ShouldNotBeEmpty();
            rows.ShouldAllBe(row => row.Status == "Failed");
            rows.ShouldContain(row => row.WebOrderNumber == submitted.WebOrderNumber);
            bad.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            using HttpResponseMessage cleanUp = await ops.PostAsync(Retry(rows.Single(row => row.WebOrderNumber == submitted.WebOrderNumber).Id), content: null, Ct);
            cleanUp.StatusCode.ShouldBe(HttpStatusCode.OK);
            await buyer.WaitForOrderAsync(submitted.WebOrderNumber, "Submitted");
        }
    }

    [Fact]
    public async Task A_row_a_dispatcher_holds_right_now_cannot_be_retried()
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        (_, int outboxId, _) = await OutboxTestData.StoreAsync(scope, OutboxTestData.Line(1));
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        OutboxMessageEntity held = await db.Outbox.SingleAsync(row => row.Id == outboxId, Ct);
        held.Status = OutboxStatus.Dispatching;
        held.LastAttemptAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(Ct);
        using HttpClient ops = await factory.SignedInOpsAsync();

        using HttpResponseMessage conflict = await ops.PostAsync(Retry(outboxId), content: null, Ct);

        conflict.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await conflict.ReadProblemAsync()).Detail.ShouldNotBeNull().ShouldContain("right now");
        held.Status = OutboxStatus.Done;
        await db.SaveChangesAsync(Ct);
    }
}
