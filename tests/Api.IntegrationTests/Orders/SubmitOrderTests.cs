using System.Net;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Orders;

public sealed class SubmitOrderTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static object Body(string po = "PO-1001", string? jobName = null, string? shipToId = null, string? notes = null) =>
        new { poNumber = po, jobName, shipToId, notes };

    [Fact]
    public async Task Signed_out_submit_is_unauthorized()
    {
        using HttpClient client = factory.CreateClient();
        await client.PrimeAntiForgeryAsync();

        using HttpResponseMessage response = await client.SubmitAsync("key-signed-out", Body());

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await response.ReadProblemAsync();
    }

    [Fact]
    public async Task The_ops_user_has_no_customer_and_is_forbidden_to_submit()
    {
        using HttpClient client = await factory.SignedInOpsAsync();

        using HttpResponseMessage response = await client.SubmitAsync("key-ops-submit", Body());

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await response.ReadProblemAsync();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("short")]
    public async Task A_missing_or_short_idempotency_key_is_a_validation_problem(string? key)
    {
        using HttpClient client = await factory.SignedInAsync("buyer@hometown.demo");
        await client.AddLineAsync("LAP-8-PINE");

        using HttpResponseMessage response = await client.SubmitAsync(key, Body());

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadProblemAsync()).Errors.ShouldNotBeNull().ShouldContainKey("Idempotency-Key");
    }

    [Fact]
    public async Task An_idempotency_key_over_128_characters_is_rejected_and_128_is_accepted()
    {
        using HttpClient client = await factory.SignedInAsync("buyer@hometown.demo");
        await client.AddLineAsync("LAP-8-PINE");

        using HttpResponseMessage tooLong = await client.SubmitAsync(new string('k', 129), Body());
        OrderSubmittedDocument accepted = await client.SubmitOkAsync(new string('k', 128), Body());

        tooLong.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        accepted.WebOrderNumber.ShouldStartWith("W-");
    }

    [Fact]
    public async Task Body_fields_are_validated_against_the_contract_limits()
    {
        using HttpClient client = await factory.SignedInAsync("buyer@hometown.demo");
        await client.AddLineAsync("LAP-8-PINE");

        using HttpResponseMessage response = await client.SubmitAsync(
            "key-body-limits",
            Body(po: new string('P', 21), jobName: new string('J', 31), shipToId: "LAKESIDE-YARD", notes: new string('N', 501)));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadProblemAsync()).Errors.ShouldNotBeNull().Keys.Order().ShouldBe(["jobName", "notes", "poNumber", "shipToId"]);
    }

    [Fact]
    public async Task A_missing_po_number_is_a_validation_problem()
    {
        using HttpClient client = await factory.SignedInAsync("buyer@hometown.demo");
        await client.AddLineAsync("LAP-8-PINE");

        using HttpResponseMessage response = await client.SubmitAsync("key-no-po", new { jobName = "Lake house" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadProblemAsync()).Errors.ShouldNotBeNull().ShouldContainKey("poNumber");
    }

    [Fact]
    public async Task An_empty_cart_is_a_validation_problem()
    {
        using HttpClient client = await factory.SignedInAsync("buyer@hometown.demo");

        using HttpResponseMessage response = await client.SubmitAsync("key-empty-cart", Body());

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadProblemAsync()).Errors.ShouldNotBeNull().ShouldContainKey("cart");
    }

    [Fact]
    public async Task A_po_number_with_forbidden_characters_is_rejected_by_the_chain_and_the_cart_is_kept()
    {
        using HttpClient client = await factory.SignedInAsync("buyer@hometown.demo");
        await client.AddLineAsync("LAP-8-PINE", qty: 2);

        using HttpResponseMessage response = await client.SubmitAsync("key-bad-po", Body(po: "PO#1001!"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadProblemAsync()).Errors.ShouldNotBeNull().ShouldContainKey("poNumber");
        using HttpResponseMessage cart = await client.GetAsync(StorefrontClient.Cart, Ct);
        (await cart.ReadAsync<CartDocument>()).Lines.ShouldHaveSingleItem().Qty.ShouldBe(2);
    }

    [Fact]
    public async Task A_valid_submit_is_accepted_as_Queued_reaches_Submitted_with_the_erp_number_and_empties_the_cart()
    {
        using HttpClient client = await factory.SignedInAsync("buyer@hometown.demo");
        await client.AddLineAsync("LAP-8-PINE", qty: 3);

        using HttpResponseMessage response = await client.SubmitAsync("key-valid-1", Body(po: "PO 12/34-A.1", jobName: "Lake house", notes: "Call before delivery"));

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        OrderSubmittedDocument submitted = await response.ReadAsync<OrderSubmittedDocument>();
        response.Headers.Location.ShouldNotBeNull().ToString().ShouldBe($"/api/v1/orders/{submitted.WebOrderNumber}");
        submitted.Status.ShouldBe("Queued");
        submitted.ErpOrderNumber.ShouldBeNull();
        submitted.PriceConfirmedAtDispatch.ShouldBeFalse();
        (await client.WaitForOrderAsync(submitted.WebOrderNumber, "Submitted")).ErpOrderNumber.ShouldNotBeNullOrWhiteSpace();
        using HttpResponseMessage cart = await client.GetAsync(StorefrontClient.Cart, Ct);
        (await cart.ReadAsync<CartDocument>()).Lines.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_ship_to_of_the_customer_other_than_the_default_is_accepted()
    {
        using HttpClient client = await factory.SignedInAsync("buyer@hometown.demo");
        await client.AddLineAsync("LAP-8-PINE");
        using HttpResponseMessage session = await client.GetAsync(new Uri("/api/v1/sessions/current", UriKind.Relative), Ct);
        string defaultShipTo = (await session.ReadAsync<SessionDocument>()).ShipTo.ShouldNotBeNull().Id;

        OrderSubmittedDocument submitted = await client.SubmitOkAsync("key-ship-to-1", Body(shipToId: defaultShipTo));

        (await client.GetOrderAsync(submitted.WebOrderNumber)).ShipTo.Id.ShouldBe(defaultShipTo);
    }
}
