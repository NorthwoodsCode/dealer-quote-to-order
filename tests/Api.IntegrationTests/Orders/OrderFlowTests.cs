using System.Net;
using System.Net.Http.Json;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using DealerQuoteToOrder.Api.IntegrationTests.MockErp;

namespace DealerQuoteToOrder.Api.IntegrationTests.Orders;

public sealed class OrderFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_buyer_configures_a_door_orders_it_and_the_ERP_holds_one_confirmed_order_for_it()
    {
        using HttpClient client = await factory.SignedInAsync("buyer@hometown.demo");
        object selections = new { material = "fiberglass", glass = "halfLite" };

        using HttpResponseMessage validation = await client.PostAsJsonAsync(new Uri("/api/v1/configurator/entry-door/validate", UriKind.Relative), new { selections }, Ct);
        ConfigurationResultDocument configured = await validation.ReadAsync<ConfigurationResultDocument>();
        configured.Valid.ShouldBeTrue();
        decimal expectedUnit = configured.Price.ShouldNotBeNull().Total;

        using HttpResponseMessage add = await client.PostAsJsonAsync(
            StorefrontClient.CartLines,
            new { productId = "ENTRY-DOOR-SYS", uom = "EA", qty = 2, configuration = new { model = "entry-door", selections } },
            Ct);
        add.StatusCode.ShouldBe(HttpStatusCode.Created);
        await client.AddLineAsync("LAP-8-PINE", "PK", 4);

        using HttpResponseMessage submit = await client.SubmitAsync("flow-key-0001", new { poNumber = "PO-FLOW-1", jobName = "Maple Street", notes = "Gate code 4411" });

        submit.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        OrderSubmittedDocument submitted = await submit.ReadAsync<OrderSubmittedDocument>();
        submitted.Status.ShouldBe("Queued");
        submitted.ErpOrderNumber.ShouldBeNull();

        OrderDocument order = await client.WaitForOrderAsync(submitted.WebOrderNumber, "Submitted");
        order.Source.ShouldBe("web");
        order.ErpOrderNumber.ShouldNotBeNullOrWhiteSpace();
        order.ErpBatchNumber.ShouldNotBeNullOrWhiteSpace();
        order.PoNumber.ShouldBe("PO-FLOW-1");
        order.JobName.ShouldBe("Maple Street");
        order.Notes.ShouldBe("Gate code 4411");
        order.Customer.Id.ShouldBe("HOMETOWN");
        order.Currency.ShouldBe("USD");
        order.Lines.Select(line => line.LineNumber).ShouldBe([1, 2]);
        order.Lines.ShouldAllBe(line => line.ErpLineNumber != null);
        OrderLineDocument door = order.Lines[0];
        door.UnitPrice.ShouldBe(expectedUnit);
        door.ExtendedPrice.ShouldBe(expectedUnit * 2);
        door.Configuration.ShouldNotBeNull().Selections["glass"].ShouldBe("halfLite");
        order.Lines[1].UnitPrice.ShouldBe(33.86m);
        order.Total.ShouldBe(door.ExtendedPrice + order.Lines[1].ExtendedPrice);
        order.Timeline.Select(step => step.Step).ShouldBe(["Queued", "AddBatchHead", "AddBatchLine", "AddBatchLine", "Confirm"]);
        order.Timeline[0].Message.ShouldBe("Order accepted");
        order.Timeline[1].Message.ShouldBe($"Batch {order.ErpBatchNumber} created in the ERP");
        order.Timeline[^1].Message.ShouldBe($"ERP order {order.ErpOrderNumber} confirmed");

        using HttpClient erp = await factory.CreateErpClientAsync();
        OrdersSnapshotDocument snapshot = await erp.GetOrdersAsync();
        // The mock is shared by the class, so other tests' orders may sit beside this one; exactly one
        // confirmed order must carry this web order number.
        ConfirmedOrderDocument confirmed = snapshot.Orders.Where(candidate => candidate.Cuor == order.WebOrderNumber).ShouldHaveSingleItem();
        confirmed.Orno.ShouldBe(order.ErpOrderNumber);
        confirmed.Cuno.ShouldBe("HOMETOWN");
        confirmed.Yref.ShouldBe("PO-FLOW-1");
        confirmed.Oref.ShouldBe("Maple Street");
        confirmed.Lines.Select(line => line.Itno).ShouldBe(["ENTRY-DOOR-SYS", "LAP-8-PINE"]);
        confirmed.Lines.Select(line => line.Orqt).ShouldBe(["2", "4"]);
        confirmed.Lines[0].Sapr.ShouldBe(expectedUnit.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task Resubmitting_with_the_same_key_returns_the_same_order_and_creates_nothing()
    {
        using HttpClient client = await factory.SignedInAsync("buyer@lakeside.demo");
        using HttpClient erp = await factory.CreateErpClientAsync();
        await client.AddLineAsync("LAP-8-PINE", qty: 2);
        OrderSubmittedDocument first = await client.SubmitOkAsync("resubmit-key-01", new { poNumber = "PO-R-1", jobName = "Cabin" });
        await client.AddLineAsync("LAP-8-SLATE", qty: 1);

        using HttpResponseMessage again = await client.SubmitAsync("resubmit-key-01", new { poNumber = "PO-R-1", jobName = "Cabin" });

        again.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        OrderSubmittedDocument second = await again.ReadAsync<OrderSubmittedDocument>();
        second.WebOrderNumber.ShouldBe(first.WebOrderNumber);
        await client.WaitForOrderAsync(first.WebOrderNumber, "Submitted");
        (await erp.GetOrdersAsync()).Orders.Count(order => order.Cuor == first.WebOrderNumber).ShouldBe(1);
        using HttpResponseMessage cart = await client.GetAsync(StorefrontClient.Cart, Ct);
        (await cart.ReadAsync<CartDocument>()).Lines.ShouldHaveSingleItem().ProductId.ShouldBe("LAP-8-SLATE");
        using HttpResponseMessage list = await client.GetAsync(StorefrontClient.Orders, Ct);
        (await list.ReadAsync<List<OrderSummaryDocument>>()).Count(summary => summary.PoNumber == "PO-R-1").ShouldBe(1);
    }

    [Fact]
    public async Task LAKESIDE_orders_need_a_job_name_and_HOMETOWN_orders_do_not()
    {
        using HttpClient lakeside = await factory.SignedInAsync("buyer@lakeside.demo");
        await lakeside.AddLineAsync("LAP-8-PINE");

        using HttpResponseMessage rejected = await lakeside.SubmitAsync("lakeside-key-01", new { poNumber = "PO-L-1" });
        OrderSubmittedDocument accepted = await lakeside.SubmitOkAsync("lakeside-key-02", new { poNumber = "PO-L-1", jobName = "Cabin" });

        rejected.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await rejected.ReadProblemAsync()).Errors.ShouldNotBeNull()["jobName"].ShouldBe(["LAKESIDE orders need a job name."]);
        accepted.Status.ShouldBe("Queued");
        await lakeside.WaitForOrderAsync(accepted.WebOrderNumber, "Submitted");

        using HttpClient hometown = await factory.SignedInAsync("buyer@hometown.demo");
        await hometown.AddLineAsync("LAP-8-PINE");
        OrderSubmittedDocument noJob = await hometown.SubmitOkAsync("hometown-key-01", new { poNumber = "PO-H-1" });
        noJob.Status.ShouldBe("Queued");
        await hometown.WaitForOrderAsync(noJob.WebOrderNumber, "Submitted");
    }

    [Fact]
    public async Task A_whitespace_job_name_does_not_satisfy_the_LAKESIDE_rule()
    {
        using HttpClient lakeside = await factory.SignedInAsync("buyer@lakeside.demo");
        await lakeside.AddLineAsync("LAP-8-PINE");

        using HttpResponseMessage rejected = await lakeside.SubmitAsync("lakeside-key-03", new { poNumber = "PO-L-2", jobName = "   " });

        rejected.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await rejected.ReadProblemAsync()).Errors.ShouldNotBeNull().ShouldContainKey("jobName");
    }
}
