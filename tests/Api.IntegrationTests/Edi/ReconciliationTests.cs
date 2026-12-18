using System.Net;
using DealerQuoteToOrder.Api.Edi;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using DealerQuoteToOrder.Edi.Certification;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Edi;

/// <summary>The acknowledged price against the invoiced one: pending before the invoice, one differing line after it, filters and validation.</summary>
public sealed class ReconciliationTests : IAsyncLifetime
{
    private ApiFactory factory = null!;
    private HttpClient ops = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        factory = new ApiFactory();
        ops = await factory.SignedInOpsAsync();
    }

    public ValueTask DisposeAsync()
    {
        ops.Dispose();
        factory.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Before_the_invoice_every_line_of_the_price_variance_order_is_pending_with_its_acknowledged_and_order_prices()
    {
        EdiDocumentSummaryDocument inbound = await ops.WaitForInboundAsync(await ops.DropFixtureAsync("BIGBOX", "price-variance"));
        await ops.WaitForOrderAsync(inbound.WebOrderNumber!, "Submitted");

        EdiReconciliationDocument result = await ReadAsync($"?documentId={inbound.Id}");

        result.Rows.Count.ShouldBe(3);
        result.Rows.ShouldAllBe(row => row.Comparison == "pending" && row.InvoicedUnitPrice == null && row.Delta == null && row.InvoiceNumber == null);
        result.Rows.ShouldAllBe(row => row.DocumentId == inbound.Id && row.PartnerId == "BIGBOX" && row.PoNumber == "4500012348" && row.WebOrderNumber == inbound.WebOrderNumber && row.OrderStatus == "Submitted" && row.Currency == "USD");
        EdiReconciliationRowDocument posts = result.Rows[1];
        (posts.LineNumber, posts.ProductId, posts.Qty, posts.Uom, posts.Status).ShouldBe(("2", "CORNER-POST-OS", 30, "EA", "accepted"));
        (posts.PoUnitPrice, posts.AcknowledgedUnitPrice, posts.OrderUnitPrice).ShouldBe((19.80m, 19.80m, 19.47m));
        result.Rows.Select(row => (row.AcknowledgedUnitPrice, row.OrderUnitPrice, row.Status)).ShouldBe([(14.70m, 14.70m, "price-changed"), (19.80m, 19.47m, "accepted"), (408.00m, 408.00m, "price-changed")]);
        result.Partners.Single().ShouldBe(new EdiReconciliationPartnerDocument("BIGBOX", "USD", 0, 0, 3, 0, 0, 0m, 0m));
    }

    [Fact]
    public async Task After_the_invoice_the_line_accepted_inside_the_tolerance_differs_by_the_difference_times_the_quantity()
    {
        EdiDocumentSummaryDocument inbound = await ops.WaitForInboundAsync(await ops.DropFixtureAsync("BIGBOX", "price-variance"));
        ShipOrderOutcomeDocument shipped = await ShipAsync(inbound.WebOrderNumber!);

        EdiReconciliationDocument result = await ReadAsync("?partnerId=BIGBOX");

        result.Rows.Select(row => row.Comparison).ShouldBe(["matched", "differs", "matched"]);
        result.Rows.Select(row => row.Delta).ShouldBe([0m, 9.90m, 0m]);
        result.Rows.ShouldAllBe(row => row.OrderStatus == "Invoiced" && row.InvoiceNumber == shipped.InvoiceNumber);
        EdiReconciliationRowDocument posts = result.Rows[1];
        (posts.AcknowledgedUnitPrice, posts.OrderUnitPrice, posts.InvoicedUnitPrice).ShouldBe((19.80m, 19.47m, 19.47m));
        result.Partners.Single().ShouldBe(new EdiReconciliationPartnerDocument("BIGBOX", "USD", 3, 1, 0, 0, 0, 9.90m, 9.90m));
    }

    [Fact]
    public async Task A_clean_order_matches_on_every_line_once_it_is_invoiced()
    {
        EdiDocumentSummaryDocument inbound = await ops.WaitForInboundAsync(await ops.DropFixtureAsync("BIGBOX", "clean"));
        await ShipAsync(inbound.WebOrderNumber!);

        EdiReconciliationDocument result = await ReadAsync($"?documentId={inbound.Id}");

        result.Rows.ShouldNotBeEmpty();
        result.Rows.ShouldAllBe(row => row.Comparison == "matched" && row.Delta == 0m && row.AcknowledgedUnitPrice == row.InvoicedUnitPrice);
        EdiReconciliationPartnerDocument partner = result.Partners.Single();
        (partner.Compared, partner.Differing, partner.Pending, partner.Net, partner.Absolute).ShouldBe((result.Rows.Count, 0, 0, 0m, 0m));
    }

    [Fact]
    public async Task A_rejected_line_has_no_acknowledged_price_and_the_rest_of_the_order_waits_for_its_invoice()
    {
        EdiDocumentSummaryDocument inbound = await ops.WaitForInboundAsync(await ops.DropContentAsync("LAKEPART", PriceVarianceFor("LAKEPART"), "lake-variance.edi"));
        inbound.Status.ShouldBe("Ordered");

        EdiReconciliationDocument result = await ReadAsync("?partnerId=LAKEPART");

        result.Rows.Count.ShouldBe(2);
        EdiReconciliationRowDocument rejected = result.Rows.Single(row => row.Status == "rejected");
        (rejected.Comparison, rejected.AcknowledgedUnitPrice, rejected.OrderUnitPrice, rejected.Delta).ShouldBe(("rejected", null, null, null));
        result.Rows.Single(row => row.Status != "rejected").Comparison.ShouldBe("pending");
        result.Partners.Single().ShouldBe(new EdiReconciliationPartnerDocument("LAKEPART", "USD", 0, 0, 1, 0, 0, 0m, 0m));
    }

    [Fact]
    public async Task The_filters_narrow_by_partner_and_by_document_and_an_unknown_partner_gives_nothing()
    {
        EdiDocumentSummaryDocument bigbox = await ops.WaitForInboundAsync(await ops.DropFixtureAsync("BIGBOX", "price-variance"));
        EdiDocumentSummaryDocument lake = await ops.WaitForInboundAsync(await ops.DropContentAsync("LAKEPART", PriceVarianceFor("LAKEPART"), "lake-variance.edi"));
        lake.Status.ShouldBe("Ordered");

        EdiReconciliationDocument everything = await ReadAsync(string.Empty);
        EdiReconciliationDocument bigboxOnly = await ReadAsync("?partnerId=BIGBOX");
        EdiReconciliationDocument lakeDocument = await ReadAsync($"?documentId={lake.Id}");
        EdiReconciliationDocument nobody = await ReadAsync("?partnerId=NOBODY");

        everything.Rows.Select(row => row.DocumentId).Distinct().ShouldBe([lake.Id, bigbox.Id]);
        everything.Partners.Select(partner => partner.PartnerId).ShouldBe(["BIGBOX", "LAKEPART"]);
        bigboxOnly.Rows.ShouldAllBe(row => row.PartnerId == "BIGBOX");
        bigboxOnly.Partners.Single().PartnerId.ShouldBe("BIGBOX");
        lakeDocument.Rows.ShouldAllBe(row => row.DocumentId == lake.Id);
        nobody.Rows.ShouldBeEmpty();
        nobody.Partners.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("?documentId=0", "documentId")]
    [InlineData("?documentId=-4", "documentId")]
    [InlineData("?partnerId=ABCDEFGHIJKLMNOPQRSTUVWXYZABCDEFG", "partnerId")]
    public async Task A_bad_filter_is_a_validation_problem(string query, string field)
    {
        using HttpResponseMessage response = await ops.GetAsync(new Uri("/api/v1/ops/edi/reconciliation" + query, UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadProblemAsync()).Errors.ShouldNotBeNull().ShouldContainKey(field);
    }

    private async Task<EdiReconciliationDocument> ReadAsync(string query)
    {
        using HttpResponseMessage response = await ops.GetAsync(new Uri("/api/v1/ops/edi/reconciliation" + query, UriKind.Relative), Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.ReadAsync<EdiReconciliationDocument>();
    }

    private async Task<ShipOrderOutcomeDocument> ShipAsync(string webOrderNumber)
    {
        OrderDocument placed = await ops.WaitForOrderAsync(webOrderNumber, "Submitted");
        using HttpResponseMessage response = await ops.PostAsync(new Uri($"/api/v1/ops/erp-orders/{placed.ErpOrderNumber}/ship", UriKind.Relative), content: null, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        ShipOrderOutcomeDocument outcome = await response.ReadAsync<ShipOrderOutcomeDocument>();
        outcome.Status.ShouldBe("Invoiced");
        return outcome;
    }

    private string PriceVarianceFor(string partnerId)
    {
        PartnerDirectory partners = factory.Services.GetRequiredService<PartnerDirectory>();
        PartnerRuntime partner = partners.Find(partnerId).ShouldNotBeNull();
        return CertificationScenarios.Build(partner.Profile, partner.Items, partner.Prices, DateTimeOffset.UtcNow)
            .Single(scenario => scenario.Scenario == EdiScenario.PriceVariance).Content;
    }
}
