using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.MockErp;

public sealed class ShipEventsTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Shipping_an_order_posts_shipped_then_invoiced_with_the_secret_and_records_the_shipment()
    {
        RecordingApi api = new();
        using MockErpFactory factory = new() { ApiHandler = () => api };
        using HttpClient client = await factory.CreateAuthorizedClientAsync();
        (await client.PostResetAsync()).Dispose();
        string order = await ConfirmOrderAsync(client);

        using HttpResponseMessage response = await client.PostAsync(new Uri($"/_events/ship/{order}", UriKind.Relative), content: null, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using JsonDocument outcome = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        outcome.RootElement.GetProperty("orno").GetString().ShouldBe(order);
        outcome.RootElement.GetProperty("posted").EnumerateArray().Select(item => item.GetString()).ShouldBe(["shipped", "invoiced"]);
        JsonElement shipment = outcome.RootElement.GetProperty("shipment");
        shipment.GetProperty("carrier").GetString().ShouldBe("DMFL");
        shipment.GetProperty("carrierName").GetString().ShouldBe("Demo Freight Lines");
        shipment.GetProperty("billOfLading").GetString().ShouldBe("BOL" + order[2..]);
        shipment.GetProperty("packCount").GetInt32().ShouldBe(2);
        shipment.GetProperty("packWeightsLbs").EnumerateArray().Select(weight => weight.GetDecimal()).ShouldBe([25m, 25m]);
        shipment.GetProperty("invoiceNumber").GetString().ShouldBe("IN000001");
        shipment.GetProperty("invoiceAmount").GetDecimal().ShouldBe(2 * 14.70m + 3 * 8.29m);
        shipment.GetProperty("currency").GetString().ShouldBe("USD");

        api.Calls.Count.ShouldBe(2);
        api.Calls.ShouldAllBe(call => call.Path == "/api/v1/internal/erp-events" && call.Secret == MockErpFactory.EventsSecret);
        using JsonDocument shipped = JsonDocument.Parse(api.Calls[0].Body);
        shipped.RootElement.GetProperty("type").GetString().ShouldBe("shipped");
        shipped.RootElement.GetProperty("orderNo").GetString().ShouldBe(order);
        shipped.RootElement.GetProperty("shipment").GetProperty("packCount").GetInt32().ShouldBe(2);
        using JsonDocument invoiced = JsonDocument.Parse(api.Calls[1].Body);
        invoiced.RootElement.GetProperty("type").GetString().ShouldBe("invoiced");
        invoiced.RootElement.GetProperty("invoice").GetProperty("invoiceNumber").GetString().ShouldBe("IN000001");

        OrdersSnapshotWithShipment snapshot = await ReadSnapshotAsync(client);
        snapshot.Orders.Single().Shipment.ShouldNotBeNull().InvoiceNumber.ShouldBe("IN000001");
        snapshot.Orders.Single().Orst.ShouldBe("66");
    }

    [Fact]
    public async Task A_request_body_overrides_the_defaults()
    {
        RecordingApi api = new();
        using MockErpFactory factory = new() { ApiHandler = () => api };
        using HttpClient client = await factory.CreateAuthorizedClientAsync();
        (await client.PostResetAsync()).Dispose();
        string order = await ConfirmOrderAsync(client);

        using HttpResponseMessage response = await client.PostAsJsonAsync(
            new Uri($"/_events/ship/{order}", UriKind.Relative),
            new { carrier = "ABCD", carrierName = "Alpha Freight", billOfLading = "BOL-X", packWeightsLbs = new[] { 10.5, 12.0, 30.0 } },
            Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using JsonDocument body = JsonDocument.Parse(api.Calls[0].Body);
        JsonElement shipment = body.RootElement.GetProperty("shipment");
        shipment.GetProperty("carrier").GetString().ShouldBe("ABCD");
        shipment.GetProperty("billOfLading").GetString().ShouldBe("BOL-X");
        shipment.GetProperty("packCount").GetInt32().ShouldBe(3);
    }

    [Fact]
    public async Task Shipping_twice_is_409_and_an_unknown_order_is_404()
    {
        RecordingApi api = new();
        using MockErpFactory factory = new() { ApiHandler = () => api };
        using HttpClient client = await factory.CreateAuthorizedClientAsync();
        (await client.PostResetAsync()).Dispose();
        string order = await ConfirmOrderAsync(client);
        (await client.PostAsync(new Uri($"/_events/ship/{order}", UriKind.Relative), content: null, Ct)).Dispose();

        using HttpResponseMessage again = await client.PostAsync(new Uri($"/_events/ship/{order}", UriKind.Relative), content: null, Ct);
        using HttpResponseMessage missing = await client.PostAsync(new Uri("/_events/ship/CO999999", UriKind.Relative), content: null, Ct);

        again.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await again.ReadProblemAsync();
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await missing.ReadProblemAsync();
        api.Calls.Count.ShouldBe(2);
    }

    [Theory]
    [InlineData("{\"carrier\":\"A\"}")]
    [InlineData("{\"carrier\":\"ABCDE\"}")]
    [InlineData("{\"packCount\":0}")]
    [InlineData("{\"packCount\":1000}")]
    [InlineData("{\"packWeightsLbs\":[0]}")]
    [InlineData("{\"packCount\":2,\"packWeightsLbs\":[5]}")]
    [InlineData("{\"billOfLading\":\"0123456789012345678901234567890\"}")]
    public async Task A_value_out_of_range_is_a_400_problem_and_nothing_ships(string json)
    {
        RecordingApi api = new();
        using MockErpFactory factory = new() { ApiHandler = () => api };
        using HttpClient client = await factory.CreateAuthorizedClientAsync();
        (await client.PostResetAsync()).Dispose();
        string order = await ConfirmOrderAsync(client);
        using StringContent body = new(json, System.Text.Encoding.UTF8, "application/json");

        using HttpResponseMessage response = await client.PostAsync(new Uri($"/_events/ship/{order}", UriKind.Relative), body, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await response.ReadProblemAsync();
        api.Calls.ShouldBeEmpty();
        (await ReadSnapshotAsync(client)).Orders.Single().Shipment.ShouldBeNull();
    }

    [Fact]
    public async Task Without_a_token_shipping_is_401()
    {
        using MockErpFactory factory = new();
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.PostAsync(new Uri("/_events/ship/CO000001", UriKind.Relative), content: null, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await response.ReadProblemAsync();
    }

    [Fact]
    public async Task When_the_Api_refuses_the_shipped_event_the_shipment_is_rolled_back_with_a_502_and_the_invoice_number_is_reused()
    {
        RecordingApi api = new() { RefuseFrom = 1 };
        using MockErpFactory factory = new() { ApiHandler = () => api };
        using HttpClient client = await factory.CreateAuthorizedClientAsync();
        (await client.PostResetAsync()).Dispose();
        string order = await ConfirmOrderAsync(client);

        using HttpResponseMessage failed = await client.PostAsync(new Uri($"/_events/ship/{order}", UriKind.Relative), content: null, Ct);

        failed.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        (await failed.ReadProblemAsync()).Detail.ShouldNotBeNull().ShouldContain("rolled back");
        (await ReadSnapshotAsync(client)).Orders.Single().Shipment.ShouldBeNull();

        api.RefuseFrom = null;
        using HttpResponseMessage retried = await client.PostAsync(new Uri($"/_events/ship/{order}", UriKind.Relative), content: null, Ct);
        retried.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadSnapshotAsync(client)).Orders.Single().Shipment.ShouldNotBeNull().InvoiceNumber.ShouldBe("IN000001");
    }

    [Fact]
    public async Task When_the_Api_refuses_only_the_invoice_event_the_shipment_stands_and_shipping_again_resends_just_the_invoice()
    {
        RecordingApi api = new() { RefuseFrom = 2 };
        using MockErpFactory factory = new() { ApiHandler = () => api };
        using HttpClient client = await factory.CreateAuthorizedClientAsync();
        (await client.PostResetAsync()).Dispose();
        string order = await ConfirmOrderAsync(client);

        using HttpResponseMessage failed = await client.PostAsync(new Uri($"/_events/ship/{order}", UriKind.Relative), content: null, Ct);

        failed.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        (await failed.ReadProblemAsync()).Detail.ShouldNotBeNull().ShouldContain("shipment stands");
        (await ReadSnapshotAsync(client)).Orders.Single().Shipment.ShouldNotBeNull().InvoiceNumber.ShouldBe("IN000001");

        api.RefuseFrom = null;
        using HttpResponseMessage retried = await client.PostAsync(new Uri($"/_events/ship/{order}", UriKind.Relative), content: null, Ct);
        retried.StatusCode.ShouldBe(HttpStatusCode.OK);
        using JsonDocument outcome = JsonDocument.Parse(await retried.Content.ReadAsStringAsync(Ct));
        outcome.RootElement.GetProperty("posted").EnumerateArray().Select(element => element.GetString()).ShouldBe(["invoiced"]);
        api.Calls.Count.ShouldBe(3);
        api.Calls[2].Body.ShouldContain("\"invoiced\"");

        using HttpResponseMessage third = await client.PostAsync(new Uri($"/_events/ship/{order}", UriKind.Relative), content: null, Ct);
        third.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task With_no_Api_listening_shipping_is_a_502_and_rolls_back()
    {
        using MockErpFactory factory = new();
        using HttpClient client = await factory.CreateAuthorizedClientAsync();
        (await client.PostResetAsync()).Dispose();
        string order = await ConfirmOrderAsync(client);

        using HttpResponseMessage response = await client.PostAsync(new Uri($"/_events/ship/{order}", UriKind.Relative), content: null, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        (await ReadSnapshotAsync(client)).Orders.Single().Shipment.ShouldBeNull();
    }

    [Fact]
    public async Task Ship_goes_through_the_chaos_faults_and_reset_clears_shipments_and_the_invoice_counter()
    {
        RecordingApi api = new();
        using MockErpFactory factory = new() { ApiHandler = () => api };
        using HttpClient client = await factory.CreateAuthorizedClientAsync();
        (await client.PostResetAsync()).Dispose();
        string order = await ConfirmOrderAsync(client);
        await client.SetChaosAsync(new { down = true });

        using HttpResponseMessage refused = await client.PostAsync(new Uri($"/_events/ship/{order}", UriKind.Relative), content: null, Ct);
        await client.SetChaosAsync(new { down = false });
        using HttpResponseMessage shipped = await client.PostAsync(new Uri($"/_events/ship/{order}", UriKind.Relative), content: null, Ct);
        (await client.PostResetAsync()).Dispose();
        string next = await ConfirmOrderAsync(client);
        using HttpResponseMessage second = await client.PostAsync(new Uri($"/_events/ship/{next}", UriKind.Relative), content: null, Ct);

        refused.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await ReadSnapshotAsync(client)).Orders.Single().Shipment.ShouldNotBeNull("the second ship, after chaos cleared, recorded the shipment");
        shipped.StatusCode.ShouldBe(HttpStatusCode.OK);
        second.StatusCode.ShouldBe(HttpStatusCode.OK);
        order.ShouldBe(next);
        using JsonDocument outcome = JsonDocument.Parse(await second.Content.ReadAsStringAsync(Ct));
        outcome.RootElement.GetProperty("shipment").GetProperty("invoiceNumber").GetString().ShouldBe("IN000001");
    }

    private static async Task<string> ConfirmOrderAsync(HttpClient client)
    {
        ExecuteEnvelopeDocument head = await client.ExecuteAsync("OIS100MI", "AddBatchHead", ("CUNO", "BIGBOX"), ("CUOR", "W-000001"), ("CUCD", "USD"));
        string batch = head.Record["ORNO"];
        await client.ExecuteAsync("OIS100MI", "AddBatchLine", ("ORNO", batch), ("ITNO", "LAP-8-PINE"), ("ORQT", "2"), ("ALUN", "EA"), ("SAPR", "14.70"));
        await client.ExecuteAsync("OIS100MI", "AddBatchLine", ("ORNO", batch), ("ITNO", "TRIMBD-1X4-PN"), ("ORQT", "3"), ("ALUN", "EA"), ("SAPR", "8.29"));
        ExecuteEnvelopeDocument confirmed = await client.ExecuteAsync("OIS100MI", "Confirm", ("ORNO", batch));
        return confirmed.Record["ORNO"];
    }

    private static async Task<OrdersSnapshotWithShipment> ReadSnapshotAsync(HttpClient client)
    {
        using HttpResponseMessage response = await client.GetAsync(new Uri("/_orders", UriKind.Relative), Ct);
        return await response.ReadAsync<OrdersSnapshotWithShipment>();
    }

    private sealed record ShipmentDocument(string Carrier, string InvoiceNumber, decimal InvoiceAmount);

    private sealed record OrderWithShipment(string Orno, string Orst, ShipmentDocument? Shipment);

    private sealed record OrdersSnapshotWithShipment(List<OrderWithShipment> Orders);

    private sealed class RecordingApi : HttpMessageHandler
    {
        public List<(string Path, string? Secret, string Body)> Calls { get; } = [];

        public int? RefuseFrom { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string body = await request.Content!.ReadAsStringAsync(cancellationToken);
            request.Headers.TryGetValues("X-Erp-Events-Secret", out IEnumerable<string>? secret);
            Calls.Add((request.RequestUri!.AbsolutePath, secret?.SingleOrDefault(), body));
            return new HttpResponseMessage(RefuseFrom is { } from && Calls.Count >= from ? HttpStatusCode.Conflict : HttpStatusCode.OK);
        }
    }
}
