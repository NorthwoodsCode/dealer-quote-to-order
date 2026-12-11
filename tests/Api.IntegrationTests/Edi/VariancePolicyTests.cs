using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Api.Edi;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using DealerQuoteToOrder.Edi.Certification;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Edi;

/// <summary>Sends a price-variance 850 to a partner whose policy is reject-line and to one whose policy is hold, and checks what each does with it.</summary>
public sealed class VariancePolicyTests : IAsyncLifetime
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
    [Trait("DependsOn", "HandWritten")]
    public async Task A_reject_line_partner_rejects_the_variant_line_and_orders_the_rest()
    {
        string file = await ops.DropContentAsync("LAKEPART", PriceVarianceFor("LAKEPART"), "lake-variance.edi");

        EdiDocumentSummaryDocument inbound = await ops.WaitForInboundAsync(file);

        inbound.Status.ShouldBe("Ordered");
        inbound.HasVariance.ShouldBeTrue();
        inbound.WebOrderNumber.ShouldNotBeNull();
        EdiDocumentSummaryDocument ack = (await ops.RelatedAsync(inbound.Id)).Single(document => document.Type == "855");
        string raw = (await ops.GetDocumentAsync(ack.Id)).Raw;
        raw.ShouldContain("BAK*00*AC*");
        raw.ShouldContain("ACK*IR*");
        raw.ShouldContain("ACK*IA*");
        raw.ShouldContain("REF*ZZ*");
        raw.ShouldContain("price variance");
        OrderDocument order = await ops.GetOrderAsync(inbound.WebOrderNumber!);
        order.Lines.Count.ShouldBe(1);
        order.Lines[0].ProductId.ShouldBe("TRIMBD-1X4-PN");
    }

    [Fact]
    [Trait("DependsOn", "HandWritten")]
    public async Task The_variance_report_lists_the_rejected_variant_line_of_a_reject_line_partner()
    {
        string file = await ops.DropContentAsync("LAKEPART", PriceVarianceFor("LAKEPART"), "lake-variance.edi");
        EdiDocumentSummaryDocument inbound = await ops.WaitForInboundAsync(file);

        using HttpResponseMessage response = await ops.GetAsync(new Uri("/api/v1/ops/edi/variance-report?partnerId=LAKEPART", UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);
        List<EdiVarianceRowDocument> rows = await response.ReadAsync<List<EdiVarianceRowDocument>>();
        EdiVarianceRowDocument row = rows.Single();
        row.PartnerId.ShouldBe("LAKEPART");
        row.PoNumber.ShouldBe("CERT-0004");
        row.WebOrderNumber.ShouldBe(inbound.WebOrderNumber);
        row.Action.ShouldBe("reject-line");
        row.WithinTolerance.ShouldBeFalse();
        row.VariancePercent.ShouldBeGreaterThan(1.0m);
        row.DollarImpact.ShouldBeGreaterThan(0m);
    }

    [Fact]
    [Trait("DependsOn", "HandWritten")]
    public async Task A_hold_partner_holds_the_document_sends_no_855_and_creates_no_order()
    {
        string file = await ops.DropContentAsync("HOLDPART", PriceVarianceFor("HOLDPART"), "hold-variance.edi");

        EdiDocumentSummaryDocument inbound = await ops.WaitForInboundAsync(file);

        inbound.Status.ShouldBe("Held");
        inbound.WebOrderNumber.ShouldBeNull();
        (await ops.RelatedAsync(inbound.Id)).Select(document => document.Type).ShouldNotContain("855");
        (await ops.ListDocumentsAsync("?partnerId=HOLDPART&type=855")).ShouldBeEmpty();
        (await ops.ListDocumentsAsync("?partnerId=HOLDPART&status=Held")).Select(document => document.Id).ShouldBe([inbound.Id]);
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Orders.CountAsync(order => order.PartnerId == "HOLDPART", Ct)).ShouldBe(0);
        List<EdiLineVarianceEntity> variances = await db.EdiLineVariances.Where(row => row.PartnerId == "HOLDPART").ToListAsync(Ct);
        variances.ShouldNotBeEmpty();
        variances.ShouldContain(row => row.Action == "hold" && !row.WithinTolerance && row.OrderId == null);
    }

    private string PriceVarianceFor(string partnerId)
    {
        PartnerDirectory partners = factory.Services.GetRequiredService<PartnerDirectory>();
        PartnerRuntime partner = partners.Find(partnerId).ShouldNotBeNull();
        return CertificationScenarios.Build(partner.Profile, partner.Items, partner.Prices, DateTimeOffset.UtcNow)
            .Single(scenario => scenario.Scenario == EdiScenario.PriceVariance).Content;
    }
}
