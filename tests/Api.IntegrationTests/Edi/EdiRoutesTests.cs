using System.Net;
using System.Net.Http.Json;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Edi;

public sealed class EdiRoutesTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Partners_lists_every_profile_in_the_folder_with_its_policy()
    {
        using HttpClient ops = await factory.SignedInOpsAsync();

        using HttpResponseMessage response = await ops.GetAsync(new Uri("/api/v1/edi/partners", UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        List<EdiPartnerDocument> partners = await response.ReadAsync<List<EdiPartnerDocument>>();
        partners.Select(partner => partner.Id).ShouldBe(["BIGBOX", "CONTRACTPART", "HOLDPART", "LAKEPART"]);
        EdiPartnerDocument bigBox = partners[0];
        bigBox.Name.ShouldBe("BigBox Home Centers");
        bigBox.CustomerId.ShouldBe("BIGBOX");
        bigBox.Version.ShouldBe("004010");
        bigBox.InterchangeQualifier.ShouldBe("ZZ");
        bigBox.InterchangeId.ShouldBe("BIGBOXDEMO");
        bigBox.PriceTolerancePercent.ShouldBe(2.0m);
        bigBox.PriceVarianceAction.ShouldBe("accept-at-contract");
        bigBox.Gs1CompanyPrefix.ShouldBe("0999999");
        partners[1].PriceVarianceAction.ShouldBe("accept-at-contract");
        partners[2].PriceVarianceAction.ShouldBe("hold");
        partners[3].PriceVarianceAction.ShouldBe("reject-line");
    }

    [Fact]
    public async Task Fixtures_lists_the_seven_sample_documents_with_their_content()
    {
        using HttpClient ops = await factory.SignedInOpsAsync();

        List<EdiFixtureDocument> fixtures = await ops.GetFixturesAsync();

        fixtures.Select(fixture => fixture.Name).ShouldBe(["clean", "unknown-item", "uom-mismatch", "price-variance", "duplicate-po", "malformed-envelope", "non-default-delimiters"]);
        fixtures.ShouldAllBe(fixture => fixture.PartnerId == "BIGBOX" && fixture.Content.StartsWith("ISA", StringComparison.Ordinal) && fixture.Title.Length > 0);
        fixtures.Select(fixture => fixture.Scenario).ShouldBe(fixtures.Select(fixture => fixture.Name));
    }

    [Theory]
    [InlineData("GET", "/api/v1/edi/partners")]
    [InlineData("GET", "/api/v1/edi/fixtures")]
    [InlineData("POST", "/api/v1/edi/playground")]
    [InlineData("GET", "/api/v1/ops/edi/documents")]
    [InlineData("GET", "/api/v1/ops/edi/documents/1")]
    [InlineData("GET", "/api/v1/ops/edi/variance-report")]
    [InlineData("GET", "/api/v1/ops/edi/reconciliation")]
    [InlineData("POST", "/api/v1/ops/edi/inbox/BIGBOX")]
    [InlineData("POST", "/api/v1/ops/erp-orders/CO000001/ship")]
    public async Task Every_EDI_route_needs_the_ops_role(string method, string path)
    {
        using HttpClient anonymous = factory.CreateClient();
        using HttpClient buyer = await factory.SignedInAsync("buyer@hometown.demo");
        using HttpRequestMessage anonymousRequest = Request(method, path);
        using HttpRequestMessage buyerRequest = Request(method, path);

        using HttpResponseMessage unauthenticated = await anonymous.SendAsync(anonymousRequest, Ct);
        using HttpResponseMessage forbidden = await buyer.SendAsync(buyerRequest, Ct);

        unauthenticated.StatusCode.ShouldBeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.BadRequest);
        forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await forbidden.ReadProblemAsync();
    }

    [Fact]
    public async Task Without_a_session_every_EDI_read_route_is_401()
    {
        using HttpClient anonymous = factory.CreateClient();

        foreach (string path in new[] { "/api/v1/edi/partners", "/api/v1/edi/fixtures", "/api/v1/ops/edi/documents", "/api/v1/ops/edi/variance-report", "/api/v1/ops/edi/reconciliation" })
        {
            using HttpResponseMessage response = await anonymous.GetAsync(new Uri(path, UriKind.Relative), Ct);
            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, path);
            await response.ReadProblemAsync();
        }
    }

    [Fact]
    public async Task The_playground_reports_a_text_that_is_not_X12_as_a_rejected_envelope_with_a_reader_error_and_no_acknowledgment()
    {
        using HttpClient ops = await factory.SignedInOpsAsync();

        EdiPlaygroundDocument result = await ops.PlaygroundAsync("BIGBOX", "this is not an interchange");

        result.PartnerId.ShouldBe("BIGBOX");
        result.Segments.ShouldBeEmpty();
        result.Envelope.Status.ShouldBe("rejected");
        result.Envelope.Errors.ShouldHaveSingleItem().Code.ShouldBe("READER");
        result.Ack997.ShouldBeNull();
        result.Ack855.ShouldBeNull();
        result.Document.ShouldBeNull();
        result.Mapping.ShouldBeNull();
    }

    [Fact]
    public async Task The_playground_answers_the_same_text_the_library_serializes_with_camel_case_and_no_nulls()
    {
        using HttpClient ops = await factory.SignedInOpsAsync();

        using HttpResponseMessage response = await ops.PostAsJsonAsync(new Uri("/api/v1/edi/playground", UriKind.Relative), new { partnerId = "BIGBOX", content = "ISA" }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/json");
        string text = await response.Content.ReadAsStringAsync(Ct);
        text.ShouldBe("{\"partnerId\":\"BIGBOX\",\"segments\":[],\"envelope\":{\"status\":\"rejected\",\"errors\":[{\"code\":\"READER\",\"message\":\"The ISA segment must be 106 characters long; the text has 3. (at offset 3)\"}]}}");
    }

    [Fact]
    public async Task The_playground_validates_its_input_and_names_an_unknown_partner()
    {
        using HttpClient ops = await factory.SignedInOpsAsync();

        using HttpResponseMessage empty = await ops.PostAsJsonAsync(new Uri("/api/v1/edi/playground", UriKind.Relative), new { partnerId = "", content = "" }, Ct);
        using HttpResponseMessage longPartner = await ops.PostAsJsonAsync(new Uri("/api/v1/edi/playground", UriKind.Relative), new { partnerId = new string('P', 33), content = "x" }, Ct);
        using HttpResponseMessage longContent = await ops.PostAsJsonAsync(new Uri("/api/v1/edi/playground", UriKind.Relative), new { partnerId = "BIGBOX", content = new string('x', 65537) }, Ct);
        using HttpResponseMessage unknown = await ops.PostAsJsonAsync(new Uri("/api/v1/edi/playground", UriKind.Relative), new { partnerId = "NOBODY", content = "ISA" }, Ct);
        using HttpResponseMessage noBody = await ops.PostAsync(new Uri("/api/v1/edi/playground", UriKind.Relative), new StringContent("null", System.Text.Encoding.UTF8, "application/json"), Ct);

        empty.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await empty.ReadProblemAsync()).Errors.ShouldNotBeNull().Keys.ShouldBe(["partnerId", "content"], ignoreOrder: true);
        longPartner.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        longContent.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await unknown.ReadProblemAsync();
        noBody.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task The_playground_needs_the_anti_forgery_header_from_a_browser_session()
    {
        using HttpClient ops = await factory.SignedInOpsAsync();
        ops.DefaultRequestHeaders.Remove(HttpClientExtensions.XsrfHeader);

        using HttpResponseMessage response = await ops.PostAsJsonAsync(new Uri("/api/v1/edi/playground", UriKind.Relative), new { partnerId = "BIGBOX", content = "ISA" }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadProblemAsync()).Title.ShouldBe("Anti-forgery check failed");
    }

    [Theory]
    [InlineData("?direction=sideways")]
    [InlineData("?type=999")]
    [InlineData("?status=Lost")]
    [InlineData("?webOrderNumber=W-1")]
    [InlineData("?limit=0")]
    [InlineData("?limit=501")]
    public async Task The_document_list_rejects_a_filter_value_outside_the_contract(string query)
    {
        using HttpClient ops = await factory.SignedInOpsAsync();

        using HttpResponseMessage response = await ops.GetAsync(new Uri("/api/v1/ops/edi/documents" + query, UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await response.ReadProblemAsync();
    }

    [Fact]
    public async Task An_unknown_document_is_404()
    {
        using HttpClient ops = await factory.SignedInOpsAsync();

        using HttpResponseMessage response = await ops.GetAsync(new Uri("/api/v1/ops/edi/documents/999999", UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await response.ReadProblemAsync();
    }

    [Fact]
    public async Task The_variance_report_answers_a_500_problem_while_the_query_file_holds_no_statement()
    {
        string sqlPath = Path.Combine(Path.GetTempPath(), $"dqo-variance-{Guid.NewGuid():N}.sql");
        await File.WriteAllTextAsync(sqlPath, "-- comment only, no statement\n", Ct);
        try
        {
            using Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<ApiAssembly> host = factory.WithSettings(("Edi:VarianceSqlPath", sqlPath));
            using HttpClient ops = await host.SignedInOpsAsync();

            using HttpResponseMessage response = await ops.GetAsync(new Uri("/api/v1/ops/edi/variance-report", UriKind.Relative), Ct);

            response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
            (await response.ReadProblemAsync()).Detail.ShouldBe("the report query is not written yet");
        }
        finally
        {
            File.Delete(sqlPath);
        }
    }

    [Fact]
    public async Task The_variance_report_maps_the_columns_of_whatever_query_the_file_holds_by_name()
    {
        string sqlPath = Path.Combine(Path.GetTempPath(), $"dqo-variance-{Guid.NewGuid():N}.sql");
        await File.WriteAllTextAsync(
            sqlPath,
            "-- column mapping probe\nSELECT 'BIGBOX' AS PartnerId, 'PO-1' AS PoNumber, NULL AS WebOrderNumber, '2026-12-10T09:30:00+00:00' AS ReceivedAt, '1' AS LineNumber, 'BP-1' AS BuyerPartNumber, 'LAP-8-PINE' AS ProductId, 60 AS Qty, 'EA' AS Uom, 15.64 AS PoUnitPrice, 14.70 AS ContractUnitPrice, 6.39 AS VariancePercent, 56.40 AS DollarImpact, 'accept-at-contract' AS Action, 0 AS WithinTolerance, 56.40 AS PartnerRunningImpact, 56.40 AS PartnerTotalImpact;\n",
            Ct);
        try
        {
            using Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<ApiAssembly> host = factory.WithSettings(("Edi:VarianceSqlPath", sqlPath));
            using HttpClient ops = await host.SignedInOpsAsync();

            using HttpResponseMessage response = await ops.GetAsync(new Uri("/api/v1/ops/edi/variance-report?partnerId=BIGBOX", UriKind.Relative), Ct);

            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            EdiVarianceRowDocument row = (await response.ReadAsync<List<EdiVarianceRowDocument>>()).ShouldHaveSingleItem();
            row.PartnerId.ShouldBe("BIGBOX");
            row.WebOrderNumber.ShouldBeNull();
            row.ReceivedAt.ShouldBe(DateTimeOffset.Parse("2026-12-10T09:30:00+00:00", System.Globalization.CultureInfo.InvariantCulture));
            row.Qty.ShouldBe(60);
            row.DollarImpact.ShouldBe(56.40m);
            row.WithinTolerance.ShouldBeFalse();
            row.PartnerTotalImpact.ShouldBe(56.40m);
        }
        finally
        {
            File.Delete(sqlPath);
        }
    }

    [Fact]
    public async Task Dropping_a_fixture_writes_one_file_into_the_partner_inbox_when_nothing_watches_it()
    {
        using Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<ApiAssembly> quiet = factory.WithSettings(("Edi:WatchInbox", "false"));
        using HttpClient ops = await quiet.SignedInOpsAsync();
        string inbox = Path.Combine(factory.EdiRoot, "inbox", "BIGBOX");
        foreach (string leftover in Directory.EnumerateFiles(inbox))
        {
            File.Delete(leftover);
        }

        string name = await ops.DropFixtureAsync("BIGBOX", "clean", "drop-test.edi");
        using HttpResponseMessage twice = await ops.PostAsJsonAsync(new Uri("/api/v1/ops/edi/inbox/BIGBOX", UriKind.Relative), new { fixture = "clean", fileName = "drop-test.edi" }, Ct);

        name.ShouldBe("drop-test.edi");
        File.ReadAllText(Path.Combine(inbox, name)).ShouldBe((await ops.GetFixturesAsync()).Single(fixture => fixture.Name == "clean").Content);
        Directory.EnumerateFiles(inbox).Select(Path.GetFileName).ShouldBe(["drop-test.edi"]);
        twice.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        File.Delete(Path.Combine(inbox, name));
    }

    [Fact]
    public async Task Dropping_content_without_a_file_name_makes_a_timestamped_name_and_adds_the_extension_a_given_name_lacks()
    {
        using Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<ApiAssembly> quiet = factory.WithSettings(("Edi:WatchInbox", "false"));
        using HttpClient ops = await quiet.SignedInOpsAsync();
        string inbox = Path.Combine(factory.EdiRoot, "inbox", "BIGBOX");

        string generated = await ops.DropContentAsync("BIGBOX", "ISA*test");
        string named = await ops.DropContentAsync("BIGBOX", "ISA*test", "plain-name");

        generated.ShouldEndWith("-upload.edi");
        named.ShouldBe("plain-name.edi");
        File.Delete(Path.Combine(inbox, generated));
        File.Delete(Path.Combine(inbox, named));
    }

    [Fact]
    public async Task The_inbox_drop_validates_its_input()
    {
        using HttpClient ops = await factory.SignedInOpsAsync();

        (string Json, string Partner, HttpStatusCode Status)[] cases =
        [
            ("{}", "BIGBOX", HttpStatusCode.BadRequest),
            ("{\"fixture\":\"clean\",\"content\":\"ISA\"}", "BIGBOX", HttpStatusCode.BadRequest),
            ("{\"content\":\"\"}", "BIGBOX", HttpStatusCode.BadRequest),
            ("{\"fixture\":\"clean\",\"fileName\":\"../escape.edi\"}", "BIGBOX", HttpStatusCode.BadRequest),
            ("{\"fixture\":\"clean\",\"fileName\":\"" + new string('a', 65) + "\"}", "BIGBOX", HttpStatusCode.BadRequest),
            ("{\"fixture\":\"clean\"}", "NOBODY", HttpStatusCode.NotFound),
            ("{\"fixture\":\"no-such-fixture\"}", "BIGBOX", HttpStatusCode.NotFound),
        ];
        foreach ((string json, string partner, HttpStatusCode expected) in cases)
        {
            using StringContent body = new(json, System.Text.Encoding.UTF8, "application/json");
            using HttpResponseMessage response = await ops.PostAsync(new Uri($"/api/v1/ops/edi/inbox/{partner}", UriKind.Relative), body, Ct);
            response.StatusCode.ShouldBe(expected, json);
            await response.ReadProblemAsync();
        }
    }

    private static HttpRequestMessage Request(string method, string path)
    {
        HttpRequestMessage request = new(new HttpMethod(method), new Uri(path, UriKind.Relative));
        if (method == "POST")
        {
            request.Content = JsonContent.Create(new { partnerId = "BIGBOX", content = "ISA" });
        }

        return request;
    }
}
