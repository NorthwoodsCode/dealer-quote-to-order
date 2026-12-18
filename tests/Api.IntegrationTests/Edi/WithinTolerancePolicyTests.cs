using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using DealerQuoteToOrder.Api.Edi;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using DealerQuoteToOrder.Edi.Certification;
using DealerQuoteToOrder.Edi.Mapping;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Edi;

/// <summary>
/// Sends an 850 with one line priced inside the tolerance to the partner whose profile leaves <c>withinTolerancePrice</c> out, and checks
/// that the 855, the order and the 810 all carry the contract price, where BIGBOX (<c>po</c>) acknowledges the PO price.
/// </summary>
public sealed partial class WithinTolerancePolicyTests : IAsyncLifetime
{
    private const decimal InsideTolerance = 1.015m;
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
    public async Task A_contract_partner_acknowledges_the_contract_price_inside_the_tolerance_and_the_invoice_matches_it()
    {
        (string content, decimal contract) = WithinToleranceFor(EdiTestRoot.ContractPartner);
        string file = await ops.DropContentAsync(EdiTestRoot.ContractPartner, content, "contract-within.edi");

        EdiDocumentSummaryDocument inbound = await ops.WaitForInboundAsync(file);

        (inbound.Status, inbound.HasVariance).ShouldBe(("Ordered", true));
        EdiDocumentSummaryDocument ack = (await ops.RelatedAsync(inbound.Id)).Single(document => document.Type == "855");
        string raw = (await ops.GetDocumentAsync(ack.Id)).Raw;
        raw.ShouldContain("BAK*00*AC*");
        raw.ShouldContain("ACK*IP*2*EA");
        raw.ShouldContain("ACK*IA*2*EA");
        decimal.Parse(FirstLinePrice().Match(raw).Groups[1].Value, CultureInfo.InvariantCulture).ShouldBe(contract);
        OrderDocument order = await ops.WaitForOrderAsync(inbound.WebOrderNumber!, "Submitted");
        order.Lines.Count.ShouldBe(2);
        order.Lines[0].UnitPrice.ShouldBe(contract);

        using HttpResponseMessage ship = await ops.PostAsync(new Uri($"/api/v1/ops/erp-orders/{order.ErpOrderNumber}/ship", UriKind.Relative), content: null, Ct);
        ship.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ship.ReadAsync<ShipOrderOutcomeDocument>()).Status.ShouldBe("Invoiced");

        using HttpResponseMessage response = await ops.GetAsync(new Uri($"/api/v1/ops/edi/reconciliation?documentId={inbound.Id}", UriKind.Relative), Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        EdiReconciliationDocument result = await response.ReadAsync<EdiReconciliationDocument>();
        result.Rows.Select(row => row.Comparison).ShouldBe(["matched", "matched"]);
        EdiReconciliationRowDocument first = result.Rows[0];
        (first.Status, first.AcknowledgedUnitPrice, first.OrderUnitPrice, first.InvoicedUnitPrice, first.Delta).ShouldBe(("price-changed", contract, contract, contract, 0m));
        first.PoUnitPrice.ShouldBeGreaterThan(contract);
        result.Partners.Single().ShouldBe(new EdiReconciliationPartnerDocument(EdiTestRoot.ContractPartner, "USD", 2, 0, 0, 0, 0, 0m, 0m));
    }

    [Fact]
    public async Task The_variance_row_inside_the_tolerance_stays_accepted_whichever_price_is_acknowledged()
    {
        (string content, decimal contract) = WithinToleranceFor(EdiTestRoot.ContractPartner);
        EdiDocumentSummaryDocument inbound = await ops.WaitForInboundAsync(await ops.DropContentAsync(EdiTestRoot.ContractPartner, content, "contract-within.edi"));

        using HttpResponseMessage response = await ops.GetAsync(new Uri($"/api/v1/ops/edi/variance-report?partnerId={EdiTestRoot.ContractPartner}", UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        EdiVarianceRowDocument row = (await response.ReadAsync<List<EdiVarianceRowDocument>>()).Single();
        (row.PoNumber, row.WebOrderNumber, row.Action, row.WithinTolerance, row.ContractUnitPrice).ShouldBe(("CERT-0004", inbound.WebOrderNumber, "accepted", true, contract));
        row.VariancePercent.ShouldBeInRange(1.0m, 2.0m);
        EdiDocumentDetailDocument document = await ops.GetDocumentAsync(inbound.Id);
        EdiMappedLineDocument line = document.Mapping.ShouldNotBeNull().Lines[0];
        (line.Status, line.UnitPrice, line.WithinTolerance).ShouldBe((LineStatus.PriceChanged.ToWire(), contract, true));
        line.Reason.ShouldNotBeNull().ShouldEndWith("within tolerance, acknowledged at the contract price");
    }

    /// <summary>The partner's price-variance certification 850 with its first line repriced from beyond the tolerance to 1.5 percent above the contract.</summary>
    private (string Content, decimal Contract) WithinToleranceFor(string partnerId)
    {
        PartnerDirectory partners = factory.Services.GetRequiredService<PartnerDirectory>();
        PartnerRuntime partner = partners.Find(partnerId).ShouldNotBeNull();
        string beyond = CertificationScenarios.Build(partner.Profile, partner.Items, partner.Prices, DateTimeOffset.UtcNow)
            .Single(scenario => scenario.Scenario == EdiScenario.PriceVariance).Content;
        decimal contract = partner.Prices.Quote(partner.Items.Entries[0].ProductId, "EA", 2).ShouldNotBeNull().UnitPrice;
        string within = Math.Round(contract * InsideTolerance, 2, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture);
        Match price = FirstLinePrice().Match(beyond);
        price.Success.ShouldBeTrue();
        return (beyond.Replace(price.Value, $"PO1*1*2*EA*{within}*", StringComparison.Ordinal), contract);
    }

    [GeneratedRegex(@"PO1\*1\*2\*EA\*([0-9.]+)\*")]
    private static partial Regex FirstLinePrice();
}
