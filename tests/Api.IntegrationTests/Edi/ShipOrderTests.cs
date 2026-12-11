using System.Net;
using System.Net.Http.Json;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Edi;

public sealed class ShipOrderTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Shipping_a_web_order_from_the_console_leaves_it_Invoiced_with_the_carrier_and_the_invoice_and_no_EDI_documents()
    {
        OrderDocument order = await factory.SubmittedWebOrderAsync();
        using HttpClient ops = await factory.SignedInOpsAsync();

        using HttpResponseMessage response = await ops.PostAsync(ShipRoute(order), content: null, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        ShipOrderOutcomeDocument outcome = await response.ReadAsync<ShipOrderOutcomeDocument>();
        outcome.OrderNo.ShouldBe(order.ErpOrderNumber);
        outcome.WebOrderNumber.ShouldBe(order.WebOrderNumber);
        outcome.Carrier.ShouldBe("DMFL");
        outcome.BillOfLading.ShouldBe("BOL" + order.Digits());
        outcome.PackCount.ShouldBe(1);
        outcome.InvoiceNumber.ShouldStartWith("IN");
        outcome.InvoiceAmount.ShouldBe(order.Total);
        outcome.Status.ShouldBe("Invoiced");
        outcome.Documents.ShouldBeEmpty();

        OrderDocument after = await ops.GetOrderAsync(order.WebOrderNumber);
        after.Status.ShouldBe("Invoiced");
        after.PartnerId.ShouldBeNull();
        ShipmentDocument shipment = after.Shipment.ShouldNotBeNull();
        shipment.Carrier.ShouldBe("DMFL");
        shipment.CarrierName.ShouldBe("Demo Freight Lines");
        shipment.PackCount.ShouldBe(1);
        shipment.Ssccs.ShouldBeNull();
        InvoiceDocument invoice = after.Invoice.ShouldNotBeNull();
        invoice.InvoiceNumber.ShouldBe(outcome.InvoiceNumber);
        invoice.Amount.ShouldBe(order.Total);
        invoice.Currency.ShouldBe("USD");
        after.Timeline.TakeLast(2).Select(step => step.Step).ShouldBe(["Shipped", "Invoiced"]);
        after.Timeline[^2].Message.ShouldBe($"Shipped by DMFL, BOL BOL{order.Digits()}, 1 packs");
        after.Timeline[^1].Message.ShouldBe($"Invoice {outcome.InvoiceNumber} {order.Total:0.00} USD");

        using HttpClient erp = await factory.CreateErpClientAsync();
        using HttpResponseMessage snapshot = await erp.GetAsync(new Uri("/_orders", UriKind.Relative), Ct);
        (await snapshot.Content.ReadAsStringAsync(Ct)).ShouldContain("\"invoiceNumber\":\"" + outcome.InvoiceNumber + "\"");
        using HttpResponseMessage viaApi = await ops.GetAsync(new Uri("/api/v1/ops/erp-orders", UriKind.Relative), Ct);
        (await viaApi.Content.ReadAsStringAsync(Ct)).ShouldContain("\"shipment\":{");
        using HttpResponseMessage listing = await ops.GetAsync(new Uri("/api/v1/orders", UriKind.Relative), Ct);
        listing.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task The_request_can_name_the_carrier_the_bill_of_lading_and_the_number_of_packs()
    {
        OrderDocument order = await factory.SubmittedWebOrderAsync();
        using HttpClient ops = await factory.SignedInOpsAsync();

        using HttpResponseMessage response = await ops.PostAsJsonAsync(ShipRoute(order), new { carrier = "ABCD", billOfLading = "BOL-Z", packCount = 3 }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        ShipOrderOutcomeDocument outcome = await response.ReadAsync<ShipOrderOutcomeDocument>();
        (outcome.Carrier, outcome.BillOfLading, outcome.PackCount).ShouldBe(("ABCD", "BOL-Z", 3));
        (await ops.GetOrderAsync(order.WebOrderNumber)).Shipment.ShouldNotBeNull().PackCount.ShouldBe(3);
    }

    [Fact]
    public async Task Shipping_an_order_twice_is_409_and_creates_no_second_shipment()
    {
        OrderDocument order = await factory.SubmittedWebOrderAsync();
        using HttpClient ops = await factory.SignedInOpsAsync();
        (await ops.PostAsync(ShipRoute(order), content: null, Ct)).Dispose();

        using HttpResponseMessage again = await ops.PostAsync(ShipRoute(order), content: null, Ct);

        again.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await again.ReadProblemAsync();
        (await ops.GetOrderAsync(order.WebOrderNumber)).Timeline.Count(step => step.Step == "Shipped").ShouldBe(1);
    }

    [Fact]
    public async Task An_order_the_ERP_does_not_hold_is_404()
    {
        using HttpClient ops = await factory.SignedInOpsAsync();

        using HttpResponseMessage response = await ops.PostAsync(new Uri("/api/v1/ops/erp-orders/CO999999/ship", UriKind.Relative), content: null, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await response.ReadProblemAsync();
    }

    [Theory]
    [InlineData("CO1", "{}")]
    [InlineData("CO000001", "{\"carrier\":\"A\"}")]
    [InlineData("CO000001", "{\"carrier\":\"ABCDE\"}")]
    [InlineData("CO000001", "{\"billOfLading\":\"0123456789012345678901234567890\"}")]
    [InlineData("CO000001", "{\"packCount\":0}")]
    [InlineData("CO000001", "{\"packCount\":1000}")]
    public async Task A_value_outside_the_contract_is_a_400_problem(string orderNo, string json)
    {
        using HttpClient ops = await factory.SignedInOpsAsync();
        using StringContent body = new(json, System.Text.Encoding.UTF8, "application/json");

        using HttpResponseMessage response = await ops.PostAsync(new Uri($"/api/v1/ops/erp-orders/{orderNo}/ship", UriKind.Relative), body, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await response.ReadProblemAsync();
    }

    [Fact]
    public async Task When_the_ERP_is_down_shipping_is_a_503_problem()
    {
        OrderDocument order = await factory.SubmittedWebOrderAsync();
        using HttpClient ops = await factory.SignedInOpsAsync();
        factory.ErpDown = true;
        try
        {
            using HttpResponseMessage response = await ops.PostAsync(ShipRoute(order), content: null, Ct);

            response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            await response.ReadProblemAsync();
        }
        finally
        {
            factory.ErpDown = false;
        }
    }

    [Fact]
    public async Task Shipping_is_listed_in_the_integration_log_as_the_inspection_program_shipOrder_transaction()
    {
        OrderDocument order = await factory.SubmittedWebOrderAsync();
        using HttpClient ops = await factory.SignedInOpsAsync();
        (await ops.PostAsync(ShipRoute(order), content: null, Ct)).Dispose();

        using HttpResponseMessage response = await ops.GetAsync(new Uri("/api/v1/ops/integration-log?transaction=shipOrder", UriKind.Relative), Ct);

        List<IntegrationLogEntryDocument> rows = await response.ReadAsync<List<IntegrationLogEntryDocument>>();
        IntegrationLogEntryDocument row = rows.First(entry => entry.Path.EndsWith(order.ErpOrderNumber!, StringComparison.Ordinal));
        row.Program.ShouldBe("inspection");
        row.Outcome.ShouldBe("ok");
        row.StatusCode.ShouldBe(200);
    }

    private static Uri ShipRoute(OrderDocument order) => new($"/api/v1/ops/erp-orders/{order.ErpOrderNumber}/ship", UriKind.Relative);
}
