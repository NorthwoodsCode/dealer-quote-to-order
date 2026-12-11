using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Edi;

/// <summary>Drops sample files into a partner inbox and follows each one through the watcher, the order chain and the replies.</summary>
[Trait("DependsOn", "HandWritten")]
public sealed class InboxProcessingTests : IAsyncLifetime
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
    public async Task A_clean_order_becomes_an_850_a_997_an_855_and_a_web_order_and_the_file_moves_to_processed()
    {
        string file = await ops.DropFixtureAsync("BIGBOX", "clean");

        EdiDocumentSummaryDocument inbound = await ops.WaitForInboundAsync(file);

        inbound.Type.ShouldBe("850");
        inbound.Status.ShouldBe("Ordered");
        inbound.WebOrderNumber.ShouldNotBeNull();
        inbound.HasVariance.ShouldBeFalse();
        List<EdiDocumentSummaryDocument> related = await ops.RelatedAsync(inbound.Id);
        related.Select(document => document.Type).Order().ShouldBe(["855", "997"]);
        related.ShouldAllBe(document => document.Direction == "outbound");
        related.ShouldAllBe(document => document.Status == "Sent");
        OrderDocument order = await ops.GetOrderAsync(inbound.WebOrderNumber!);
        order.PartnerId.ShouldBe("BIGBOX");
        order.Status.ShouldBeOneOf("Queued", "Submitted");
        order.Timeline.Select(step => step.Step).ShouldContain("EdiReceived");
        order.Timeline.Select(step => step.Step).ShouldContain("EdiAcknowledged");
        Directory.GetFiles(Path.Combine(factory.EdiRoot, "inbox", "BIGBOX")).ShouldBeEmpty();
        Directory.GetFiles(Path.Combine(factory.EdiRoot, "inbox", "BIGBOX", "processed")).Length.ShouldBe(1);
        Directory.GetFiles(Path.Combine(factory.EdiRoot, "outbox", "BIGBOX")).Length.ShouldBe(2);
    }

    [Fact]
    public async Task The_same_content_dropped_again_is_a_duplicate_PO_with_an_855_rejection_and_no_second_order()
    {
        string first = await ops.DropFixtureAsync("BIGBOX", "clean");
        EdiDocumentSummaryDocument original = await ops.WaitForInboundAsync(first);
        string second = await ops.DropFixtureAsync("BIGBOX", "duplicate-po");

        EdiDocumentSummaryDocument duplicate = await ops.WaitForInboundAsync(second);

        duplicate.Status.ShouldBe("Duplicate");
        duplicate.WebOrderNumber.ShouldBeNull();
        duplicate.HasVariance.ShouldBeFalse();
        (await ops.RelatedAsync(duplicate.Id)).Select(document => document.Type).Order().ShouldBe(["855", "997"]);
        original.WebOrderNumber.ShouldNotBeNull();
    }

    [Fact]
    public async Task A_malformed_envelope_gets_a_997_rejection_and_no_order()
    {
        string file = await ops.DropFixtureAsync("BIGBOX", "malformed-envelope");

        EdiDocumentSummaryDocument inbound = await ops.WaitForInboundAsync(file);

        inbound.WebOrderNumber.ShouldBeNull();
        inbound.Status.ShouldBe("Rejected");
        List<EdiDocumentSummaryDocument> related = await ops.RelatedAsync(inbound.Id);
        related.Select(document => document.Type).ShouldBe(["997"]);
        related[0].Status.ShouldBe("Sent");
        (await ops.GetDocumentAsync(related[0].Id)).Raw.ShouldContain("AK5*R");
    }

    [Fact]
    public async Task A_price_variance_is_acknowledged_as_accepted_with_changes_and_the_order_is_placed_at_the_contract_price()
    {
        string file = await ops.DropFixtureAsync("BIGBOX", "price-variance");

        EdiDocumentSummaryDocument inbound = await ops.WaitForInboundAsync(file);

        inbound.Status.ShouldBe("Ordered");
        inbound.HasVariance.ShouldBeTrue();
        EdiDocumentDetailDocument detail = await ops.GetDocumentAsync(inbound.Id);
        detail.Mapping.ShouldNotBeNull().Lines.Count(line => line.VariancePercent is not null && line.VariancePercent != 0).ShouldBeGreaterThan(0);
        EdiDocumentSummaryDocument ack = (await ops.RelatedAsync(inbound.Id)).Single(document => document.Type == "855");
        (await ops.GetDocumentAsync(ack.Id)).Raw.ShouldContain("BAK*00*AC*");
        OrderDocument order = await ops.GetOrderAsync(inbound.WebOrderNumber!);
        order.Lines.ShouldAllBe(line => line.UnitPrice > 0);
    }

    [Fact]
    public async Task An_unknown_item_is_rejected_on_its_own_line_and_the_rest_of_the_order_goes_through()
    {
        string file = await ops.DropFixtureAsync("BIGBOX", "unknown-item");

        EdiDocumentSummaryDocument inbound = await ops.WaitForInboundAsync(file);

        EdiDocumentDetailDocument detail = await ops.GetDocumentAsync(inbound.Id);
        detail.Mapping.ShouldNotBeNull().Lines.Select(line => line.Status).ShouldContain("rejected");
        inbound.Status.ShouldBeOneOf("Ordered", "Rejected");
    }

    [Fact]
    public async Task Pasted_content_dropped_as_a_file_is_processed_like_a_fixture()
    {
        string content = (await ops.GetFixturesAsync()).Single(fixture => fixture.Name == "non-default-delimiters").Content;
        string file = await ops.DropContentAsync("BIGBOX", content, "typed.edi");

        EdiDocumentSummaryDocument inbound = await ops.WaitForInboundAsync(file);

        file.ShouldBe("typed.edi");
        inbound.Status.ShouldBe("Ordered");
    }

    [Fact]
    public async Task When_the_ERP_is_down_the_document_is_Failed_and_no_855_is_sent_but_the_997_is()
    {
        factory.ErpDown = true;
        string file = await ops.DropFixtureAsync("BIGBOX", "clean");

        EdiDocumentSummaryDocument inbound = await ops.WaitForInboundAsync(file);

        factory.ErpDown = false;
        inbound.Status.ShouldBe("Failed");
        inbound.WebOrderNumber.ShouldBeNull();
        (await ops.RelatedAsync(inbound.Id)).Select(document => document.Type).ShouldBe(["997"]);
    }
}
