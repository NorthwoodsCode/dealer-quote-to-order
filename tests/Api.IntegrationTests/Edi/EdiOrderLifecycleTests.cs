using System.Net;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Edi;

/// <summary>An EDI order from the inbox to the invoice: the shipment becomes an 856 with SSCCs and an 810, and price variances reach the report.</summary>
[Trait("DependsOn", "HandWritten")]
public sealed class EdiOrderLifecycleTests : IAsyncLifetime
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
    public async Task Shipping_an_EDI_order_writes_an_856_with_valid_SSCCs_and_an_810_and_leaves_the_order_Invoiced()
    {
        EdiDocumentSummaryDocument inbound = await ops.WaitForInboundAsync(await ops.DropFixtureAsync("BIGBOX", "clean"));
        OrderDocument placed = await ops.WaitForOrderAsync(inbound.WebOrderNumber!, "Submitted");

        using HttpResponseMessage response = await ops.PostAsync(new Uri($"/api/v1/ops/erp-orders/{placed.ErpOrderNumber}/ship", UriKind.Relative), content: null, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        ShipOrderOutcomeDocument outcome = await response.ReadAsync<ShipOrderOutcomeDocument>();
        outcome.Status.ShouldBe("Invoiced");
        outcome.Documents.Select(document => document.Type).Order().ShouldBe(["810", "856"]);
        OrderDocument after = await ops.GetOrderAsync(placed.WebOrderNumber);
        after.Status.ShouldBe("Invoiced");
        List<string> ssccs = after.Shipment.ShouldNotBeNull().Ssccs.ShouldNotBeNull();
        ssccs.Count.ShouldBe(after.Shipment!.PackCount);
        ssccs.ShouldAllBe(sscc => DealerQuoteToOrder.Edi.Labels.Sscc18.IsValid(sscc));
        ssccs.Distinct().Count().ShouldBe(ssccs.Count);
        EdiDocumentSummaryDocument asn = outcome.Documents.Single(document => document.Type == "856");
        EdiDocumentDetailDocument detail = await ops.GetDocumentAsync(asn.Id);
        detail.Direction.ShouldBe("outbound");
        detail.Segments.Where(segment => segment.Id == "MAN").Select(segment => segment.Elements[1]).ShouldBe(ssccs);
        (await ops.GetDocumentAsync(outcome.Documents.Single(document => document.Type == "810").Id)).Raw.ShouldContain("BIG*");
        Directory.GetFiles(Path.Combine(factory.EdiRoot, "outbox", "BIGBOX")).Length.ShouldBe(4);
    }

    [Fact]
    public async Task A_price_variance_order_shows_up_in_the_variance_report_with_the_signed_dollar_impact()
    {
        EdiDocumentSummaryDocument inbound = await ops.WaitForInboundAsync(await ops.DropFixtureAsync("BIGBOX", "price-variance"));

        using HttpResponseMessage response = await ops.GetAsync(new Uri("/api/v1/ops/edi/variance-report?partnerId=BIGBOX", UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        List<EdiVarianceRowDocument> rows = await response.ReadAsync<List<EdiVarianceRowDocument>>();
        rows.ShouldNotBeEmpty();
        rows.ShouldAllBe(row => row.PartnerId == "BIGBOX" && row.PoNumber == inbound.PoNumber);
        rows.ShouldAllBe(row => row.DollarImpact == (row.PoUnitPrice - row.ContractUnitPrice) * row.Qty);
        rows.Select(row => row.PartnerTotalImpact).Distinct().Count().ShouldBe(1);
        rows.Select(row => row.DollarImpact).Sum().ShouldBe(rows[0].PartnerTotalImpact);
    }
}
