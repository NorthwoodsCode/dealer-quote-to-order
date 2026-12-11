using System.Net;
using System.Net.Http.Json;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Edi;

public sealed class ErpEventsRouteTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Uri Route = new("/api/v1/internal/erp-events", UriKind.Relative);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_shipped_event_moves_the_order_to_Shipped_with_a_timeline_step_and_an_invoice_event_to_Invoiced()
    {
        OrderDocument order = await factory.SubmittedWebOrderAsync();
        using HttpClient events = factory.EventsClient();
        DateTimeOffset at = DateTimeOffset.Parse("2026-12-11T10:00:00Z", System.Globalization.CultureInfo.InvariantCulture);

        using HttpResponseMessage shipped = await events.PostAsJsonAsync(Route, Shipped(order, at), Ct);
        ErpEventOutcomeDocument first = await shipped.ReadAsync<ErpEventOutcomeDocument>();
        using HttpResponseMessage invoiced = await events.PostAsJsonAsync(Route, Invoiced(order, at), Ct);
        ErpEventOutcomeDocument second = await invoiced.ReadAsync<ErpEventOutcomeDocument>();

        shipped.StatusCode.ShouldBe(HttpStatusCode.OK);
        (first.OrderNo, first.WebOrderNumber, first.Type, first.Applied, first.Status).ShouldBe((order.ErpOrderNumber!, order.WebOrderNumber, "shipped", true, "Shipped"));
        (second.OrderNo, second.WebOrderNumber, second.Type, second.Applied, second.Status).ShouldBe((order.ErpOrderNumber!, order.WebOrderNumber, "invoiced", true, "Invoiced"));
        first.Documents.ShouldBeEmpty();
        second.Documents.ShouldBeEmpty();
        using HttpClient ops = await factory.SignedInOpsAsync();
        OrderDocument after = await ops.GetOrderAsync(order.WebOrderNumber);
        after.Status.ShouldBe("Invoiced");
        ShipmentDocument shipment = after.Shipment.ShouldNotBeNull();
        (shipment.ShippedAt, shipment.Carrier, shipment.CarrierName, shipment.BillOfLading, shipment.PackCount).ShouldBe((at, "DMFL", "Demo Freight Lines", "BOL-1", 2));
        shipment.Ssccs.ShouldBeNull();
        after.Invoice.ShouldBe(new InvoiceDocument(at, "IN000042", 44.40m, "USD"));
        after.Timeline.TakeLast(2).Select(step => (step.Step, step.Message)).ShouldBe(
            [("Shipped", "Shipped by DMFL, BOL BOL-1, 2 packs"), ("Invoiced", "Invoice IN000042 44.40 USD")]);
    }

    [Fact]
    public async Task The_same_event_twice_is_applied_once()
    {
        OrderDocument order = await factory.SubmittedWebOrderAsync();
        using HttpClient events = factory.EventsClient();
        DateTimeOffset at = DateTimeOffset.UtcNow;

        using HttpResponseMessage first = await events.PostAsJsonAsync(Route, Shipped(order, at), Ct);
        using HttpResponseMessage second = await events.PostAsJsonAsync(Route, Shipped(order, at), Ct);

        (await first.ReadAsync<ErpEventOutcomeDocument>()).Applied.ShouldBeTrue();
        (await second.ReadAsync<ErpEventOutcomeDocument>()).Applied.ShouldBeFalse();
        using HttpClient ops = await factory.SignedInOpsAsync();
        (await ops.GetOrderAsync(order.WebOrderNumber)).Timeline.Count(step => step.Step == "Shipped").ShouldBe(1);
    }

    [Fact]
    public async Task An_invoice_before_the_shipment_is_409_and_changes_nothing()
    {
        OrderDocument order = await factory.SubmittedWebOrderAsync();
        using HttpClient events = factory.EventsClient();

        using HttpResponseMessage response = await events.PostAsJsonAsync(Route, Invoiced(order, DateTimeOffset.UtcNow), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await response.ReadProblemAsync();
        using HttpClient ops = await factory.SignedInOpsAsync();
        OrderDocument after = await ops.GetOrderAsync(order.WebOrderNumber);
        after.Status.ShouldBe("Submitted");
        after.Invoice.ShouldBeNull();
    }

    [Fact]
    public async Task An_invoice_in_another_currency_than_the_order_is_a_400_problem_and_changes_nothing()
    {
        OrderDocument order = await factory.SubmittedWebOrderAsync();
        using HttpClient events = factory.EventsClient();
        (await events.PostAsJsonAsync(Route, Shipped(order, DateTimeOffset.UtcNow), Ct)).Dispose();

        using HttpResponseMessage response = await events.PostAsJsonAsync(
            Route,
            new { type = "invoiced", orderNo = order.ErpOrderNumber, at = DateTimeOffset.UtcNow, invoice = new { invoiceNumber = "IN000042", amount = 44.40m, currency = "EUR" } },
            Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("invoice.currency");
        using HttpClient ops = await factory.SignedInOpsAsync();
        OrderDocument after = await ops.GetOrderAsync(order.WebOrderNumber);
        after.Status.ShouldBe("Shipped");
        after.Invoice.ShouldBeNull();
    }

    [Fact]
    public async Task An_event_for_an_order_number_nobody_holds_is_404()
    {
        using HttpClient events = factory.EventsClient();

        using HttpResponseMessage response = await events.PostAsJsonAsync(
            Route,
            new { type = "shipped", orderNo = "CO999999", at = DateTimeOffset.UtcNow, shipment = ShipmentBody() },
            Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await response.ReadProblemAsync();
    }

    [Fact]
    public async Task A_missing_or_wrong_secret_is_401_and_nothing_is_applied()
    {
        OrderDocument order = await factory.SubmittedWebOrderAsync();
        using HttpClient none = factory.EventsClient(secret: null);
        using HttpClient wrong = factory.EventsClient("not-the-secret");
        using HttpClient empty = factory.EventsClient(string.Empty);

        using HttpResponseMessage withoutHeader = await none.PostAsJsonAsync(Route, Shipped(order, DateTimeOffset.UtcNow), Ct);
        using HttpResponseMessage withWrong = await wrong.PostAsJsonAsync(Route, Shipped(order, DateTimeOffset.UtcNow), Ct);
        using HttpResponseMessage withEmpty = await empty.PostAsJsonAsync(Route, Shipped(order, DateTimeOffset.UtcNow), Ct);

        foreach (HttpResponseMessage response in new[] { withoutHeader, withWrong, withEmpty })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            await response.ReadProblemAsync();
        }

        using HttpClient ops = await factory.SignedInOpsAsync();
        (await ops.GetOrderAsync(order.WebOrderNumber)).Status.ShouldBe("Submitted");
    }

    [Fact]
    public async Task With_no_secret_configured_the_route_is_401_even_for_an_empty_header()
    {
        using Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<ApiAssembly> host = factory.WithSettings((EdiTestKeys.EventsSecret, string.Empty));
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Add("X-Erp-Events-Secret", string.Empty);

        using HttpResponseMessage response = await client.PostAsJsonAsync(Route, new { type = "shipped", orderNo = "CO000001", at = DateTimeOffset.UtcNow, shipment = ShipmentBody() }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"type\":\"sailed\",\"orderNo\":\"CO000001\",\"at\":\"2026-12-11T10:00:00Z\"}")]
    [InlineData("{\"type\":\"shipped\",\"orderNo\":\"X1\",\"at\":\"2026-12-11T10:00:00Z\",\"shipment\":{\"carrier\":\"DMFL\",\"billOfLading\":\"B\",\"packCount\":1,\"packWeightsLbs\":[1]}}")]
    [InlineData("{\"type\":\"shipped\",\"orderNo\":\"CO000001\",\"shipment\":{\"carrier\":\"DMFL\",\"billOfLading\":\"B\",\"packCount\":1,\"packWeightsLbs\":[1]}}")]
    [InlineData("{\"type\":\"shipped\",\"orderNo\":\"CO000001\",\"at\":\"2026-12-11T10:00:00Z\"}")]
    [InlineData("{\"type\":\"shipped\",\"orderNo\":\"CO000001\",\"at\":\"2026-12-11T10:00:00Z\",\"shipment\":{\"carrier\":\"D\",\"billOfLading\":\"B\",\"packCount\":1,\"packWeightsLbs\":[1]}}")]
    [InlineData("{\"type\":\"shipped\",\"orderNo\":\"CO000001\",\"at\":\"2026-12-11T10:00:00Z\",\"shipment\":{\"carrier\":\"DMFL\",\"billOfLading\":\"\",\"packCount\":1,\"packWeightsLbs\":[1]}}")]
    [InlineData("{\"type\":\"shipped\",\"orderNo\":\"CO000001\",\"at\":\"2026-12-11T10:00:00Z\",\"shipment\":{\"carrier\":\"DMFL\",\"billOfLading\":\"B\",\"packCount\":2,\"packWeightsLbs\":[1]}}")]
    [InlineData("{\"type\":\"shipped\",\"orderNo\":\"CO000001\",\"at\":\"2026-12-11T10:00:00Z\",\"shipment\":{\"carrier\":\"DMFL\",\"billOfLading\":\"B\",\"packCount\":1,\"packWeightsLbs\":[0]}}")]
    [InlineData("{\"type\":\"invoiced\",\"orderNo\":\"CO000001\",\"at\":\"2026-12-11T10:00:00Z\"}")]
    [InlineData("{\"type\":\"invoiced\",\"orderNo\":\"CO000001\",\"at\":\"2026-12-11T10:00:00Z\",\"invoice\":{\"invoiceNumber\":\"IN1\",\"amount\":-1,\"currency\":\"USD\"}}")]
    [InlineData("{\"type\":\"invoiced\",\"orderNo\":\"CO000001\",\"at\":\"2026-12-11T10:00:00Z\",\"invoice\":{\"invoiceNumber\":\"IN1\",\"amount\":1,\"currency\":\"US\"}}")]
    [InlineData("{\"type\":\"invoiced\",\"orderNo\":\"CO000001\",\"at\":\"2026-12-11T10:00:00Z\",\"invoice\":{\"invoiceNumber\":\"012345678901234567890\",\"amount\":1,\"currency\":\"USD\"}}")]
    public async Task An_event_that_breaks_the_contract_is_a_400_problem(string json)
    {
        using HttpClient events = factory.EventsClient();
        using StringContent body = new(json, System.Text.Encoding.UTF8, "application/json");

        using HttpResponseMessage response = await events.PostAsync(Route, body, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await response.ReadProblemAsync();
    }

    [Fact]
    public async Task The_route_needs_no_anti_forgery_header_and_ignores_a_browser_session()
    {
        OrderDocument order = await factory.SubmittedWebOrderAsync();
        using HttpClient buyer = await factory.SignedInAsync("buyer@hometown.demo");

        using HttpResponseMessage response = await buyer.PostAsJsonAsync(Route, Shipped(order, DateTimeOffset.UtcNow), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.ReadProblemAsync()).Title.ShouldBe("Unauthorized");
    }

    private static object ShipmentBody() => new { carrier = "DMFL", carrierName = "Demo Freight Lines", billOfLading = "BOL-1", packCount = 2, packWeightsLbs = new[] { 25.0, 25.0 } };

    private static object Shipped(OrderDocument order, DateTimeOffset at) => new { type = "shipped", orderNo = order.ErpOrderNumber, at, shipment = ShipmentBody() };

    private static object Invoiced(OrderDocument order, DateTimeOffset at) =>
        new { type = "invoiced", orderNo = order.ErpOrderNumber, at, invoice = new { invoiceNumber = "IN000042", amount = 44.40m, currency = "USD" } };
}
