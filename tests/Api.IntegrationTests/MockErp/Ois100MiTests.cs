using System.Net;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.MockErp;

public sealed class Ois100MiTests(MockErpFactory factory) : IClassFixture<MockErpFactory>
{
    private const string Program = "OIS100MI";

    private async Task<HttpClient> FreshClientAsync()
    {
        HttpClient client = await factory.CreateAuthorizedClientAsync();
        using HttpResponseMessage reset = await client.PostResetAsync();
        reset.StatusCode.ShouldBe(HttpStatusCode.OK);
        return client;
    }

    private static async Task<string> AddBatchAsync(HttpClient client, string cuno = "HOMETOWN", string? cuor = null)
    {
        (string, string)[] inputs = cuor is null ? [("CUNO", cuno)] : [("CUNO", cuno), ("CUOR", cuor)];
        ExecuteEnvelopeDocument head = await client.ExecuteAsync(Program, "AddBatchHead", inputs);
        return head.Record["ORNO"];
    }

    [Fact]
    public async Task An_unknown_transaction_is_404()
    {
        using HttpClient client = await FreshClientAsync();

        using HttpResponseMessage response = await client.SendExecuteAsync(Program, "NoSuchTransaction");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Transaction_names_are_case_sensitive()
    {
        using HttpClient client = await FreshClientAsync();

        using HttpResponseMessage response = await client.SendExecuteAsync(Program, "addbatchhead", ("CUNO", "HOMETOWN"));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task AddBatchHead_returns_a_sequenced_batch_number_and_success_counters()
    {
        using HttpClient client = await FreshClientAsync();

        ExecuteEnvelopeDocument first = await client.ExecuteAsync(Program, "AddBatchHead", ("CUNO", "HOMETOWN"));
        ExecuteEnvelopeDocument second = await client.ExecuteAsync(Program, "AddBatchHead", ("CUNO", "LAKESIDE"));

        first.Program.ShouldBe(Program);
        first.Transaction.ShouldBe("AddBatchHead");
        first.NrOfSuccessfullTransactions.ShouldBe(1);
        first.NrOfFailedTransactions.ShouldBe(0);
        first.NrOfNotProcessedTransactions.ShouldBe(0);
        first.WasTerminated.ShouldBeFalse();
        first.Single.ErrorCode.ShouldBeNull();
        first.Record["ORNO"].ShouldBe("B000001");
        first.Record["CONO"].ShouldBe("1");
        second.Record["ORNO"].ShouldBe("B000002");
    }

    [Fact]
    public async Task CONO_is_accepted_and_echoed_when_given()
    {
        using HttpClient client = await FreshClientAsync();

        ExecuteEnvelopeDocument head = await client.ExecuteAsync(Program, "AddBatchHead", ("CUNO", "BIGBOX"), ("CONO", "7"));

        head.Record["CONO"].ShouldBe("7");
    }

    [Fact]
    public async Task A_missing_or_blank_CUNO_is_MISSING_FIELD()
    {
        using HttpClient client = await FreshClientAsync();

        ExecuteEnvelopeDocument absent = await client.ExecuteAsync(Program, "AddBatchHead");
        ExecuteEnvelopeDocument blank = await client.ExecuteAsync(Program, "AddBatchHead", ("CUNO", "  "));

        foreach (ExecuteEnvelopeDocument envelope in new[] { absent, blank })
        {
            envelope.NrOfFailedTransactions.ShouldBe(1);
            envelope.NrOfSuccessfullTransactions.ShouldBe(0);
            envelope.Single.Records.ShouldBeEmpty();
            envelope.Single.ErrorCode.ShouldBe("MISSING_FIELD");
            envelope.Single.ErrorField.ShouldBe("CUNO");
            envelope.Single.ErrorMessage.ShouldNotBeNullOrWhiteSpace();
        }

        (await client.GetOrdersAsync()).Batches.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_unknown_customer_is_UNKNOWN_CUSTOMER()
    {
        using HttpClient client = await FreshClientAsync();

        ExecuteEnvelopeDocument head = await client.ExecuteAsync(Program, "AddBatchHead", ("CUNO", "NOBODY"));

        head.NrOfFailedTransactions.ShouldBe(1);
        head.Single.ErrorCode.ShouldBe("UNKNOWN_CUSTOMER");
        head.Single.ErrorField.ShouldBe("CUNO");
    }

    [Fact]
    public async Task Two_AddBatchHead_calls_with_the_same_CUOR_create_two_batches()
    {
        using HttpClient client = await FreshClientAsync();

        string first = await AddBatchAsync(client, cuor: "WEB-1001");
        string second = await AddBatchAsync(client, cuor: "WEB-1001");

        first.ShouldNotBe(second);
        OrdersSnapshotDocument snapshot = await client.GetOrdersAsync();
        snapshot.Batches.Count.ShouldBe(2);
        snapshot.Batches.ShouldAllBe(batch => batch.Cuor == "WEB-1001");
    }

    [Fact]
    public async Task AddBatchLine_numbers_lines_and_applies_defaults()
    {
        using HttpClient client = await FreshClientAsync();
        string batch = await AddBatchAsync(client);

        ExecuteEnvelopeDocument first = await client.ExecuteAsync(Program, "AddBatchLine", ("ORNO", batch), ("ITNO", "STUD-2X4-8"));
        ExecuteEnvelopeDocument second = await client.ExecuteAsync(Program, "AddBatchLine", ("ORNO", batch), ("ITNO", "OSB-7-16"), ("ORQT", "12"), ("ALUN", "SH"), ("SAPR", "9.5"), ("WHLO", "WI2"));

        first.Record["ORNO"].ShouldBe(batch);
        first.Record["PONR"].ShouldBe("1");
        second.Record["PONR"].ShouldBe("2");
        BatchLineDocument defaults = (await client.GetOrdersAsync()).Batches.Single().Lines[0];
        defaults.Orqt.ShouldBe("1");
        defaults.Alun.ShouldBe("EA");
        defaults.Sapr.ShouldBe("0");
        defaults.Whlo.ShouldBe("WI1");
    }

    [Fact]
    public async Task AddBatchLine_inherits_the_head_warehouse()
    {
        using HttpClient client = await FreshClientAsync();
        ExecuteEnvelopeDocument head = await client.ExecuteAsync(Program, "AddBatchHead", ("CUNO", "HOMETOWN"), ("WHLO", "WI3"));

        await client.ExecuteAsync(Program, "AddBatchLine", ("ORNO", head.Record["ORNO"]), ("ITNO", "A"));

        (await client.GetOrdersAsync()).Batches.Single().Lines.Single().Whlo.ShouldBe("WI3");
    }

    [Theory]
    [InlineData("ORNO")]
    [InlineData("ITNO")]
    public async Task AddBatchLine_requires_ORNO_and_ITNO(string missing)
    {
        using HttpClient client = await FreshClientAsync();
        string batch = await AddBatchAsync(client);
        (string, string)[] inputs = [("ORNO", batch), ("ITNO", "A")];

        ExecuteEnvelopeDocument line = await client.ExecuteAsync(Program, "AddBatchLine", inputs.Where(input => input.Item1 != missing).ToArray());

        line.Single.ErrorCode.ShouldBe("MISSING_FIELD");
        line.Single.ErrorField.ShouldBe(missing);
    }

    [Theory]
    [InlineData("ORQT", "abc")]
    [InlineData("ORQT", "0")]
    [InlineData("ORQT", "1.5")]
    [InlineData("ORQT", "100000")]
    [InlineData("SAPR", "abc")]
    [InlineData("SAPR", "-1")]
    public async Task AddBatchLine_rejects_malformed_numbers_naming_the_field(string field, string value)
    {
        using HttpClient client = await FreshClientAsync();
        string batch = await AddBatchAsync(client);

        ExecuteEnvelopeDocument line = await client.ExecuteAsync(Program, "AddBatchLine", ("ORNO", batch), ("ITNO", "A"), (field, value));

        line.NrOfFailedTransactions.ShouldBe(1);
        line.Single.ErrorCode.ShouldBe("MISSING_FIELD");
        line.Single.ErrorField.ShouldBe(field);
        line.Single.ErrorMessage.ShouldNotBeNull().ShouldContain(field);
    }

    [Fact]
    public async Task AddBatchLine_accepts_well_formed_numbers()
    {
        using HttpClient client = await FreshClientAsync();
        string batch = await AddBatchAsync(client);

        ExecuteEnvelopeDocument line = await client.ExecuteAsync(Program, "AddBatchLine", ("ORNO", batch), ("ITNO", "A"), ("ORQT", "12"), ("SAPR", "9.50"));

        line.NrOfSuccessfullTransactions.ShouldBe(1);
        line.Record["PONR"].ShouldBe("1");
    }

    [Fact]
    public async Task AddBatchLine_on_an_unknown_batch_is_NOT_FOUND()
    {
        using HttpClient client = await FreshClientAsync();

        ExecuteEnvelopeDocument line = await client.ExecuteAsync(Program, "AddBatchLine", ("ORNO", "B999999"), ("ITNO", "A"));

        line.Single.ErrorCode.ShouldBe("NOT_FOUND");
        line.Single.ErrorField.ShouldBe("ORNO");
    }

    [Fact]
    public async Task AddBatchLine_on_a_confirmed_batch_is_ALREADY_CONFIRMED()
    {
        using HttpClient client = await FreshClientAsync();
        string batch = await AddBatchAsync(client);
        await client.ExecuteAsync(Program, "AddBatchLine", ("ORNO", batch), ("ITNO", "A"));
        await client.ExecuteAsync(Program, "Confirm", ("ORNO", batch));

        ExecuteEnvelopeDocument line = await client.ExecuteAsync(Program, "AddBatchLine", ("ORNO", batch), ("ITNO", "B"));

        line.Single.ErrorCode.ShouldBe("ALREADY_CONFIRMED");
    }

    [Fact]
    public async Task The_happy_path_confirms_a_batch_and_reads_the_order_back()
    {
        using HttpClient client = await FreshClientAsync();
        ExecuteEnvelopeDocument head = await client.ExecuteAsync(
            Program,
            "AddBatchHead",
            ("CUNO", "LAKESIDE"),
            ("CUOR", "WEB-2001"),
            ("OREF", "northwoods"),
            ("YREF", "PO-77"),
            ("ORTP", "WEB"),
            ("ADID", "SHIP1"));
        string batch = head.Record["ORNO"];
        await client.ExecuteAsync(Program, "AddBatchLine", ("ORNO", batch), ("ITNO", "STUD-2X4-8"), ("ORQT", "40"), ("ALUN", "EA"), ("SAPR", "3.25"), ("DWDT", "20270105"), ("ITDS", "Stud 2x4x8"));
        await client.ExecuteAsync(Program, "AddBatchLine", ("ORNO", batch), ("ITNO", "OSB-7-16"), ("ORQT", "10"));

        ExecuteEnvelopeDocument confirm = await client.ExecuteAsync(Program, "Confirm", ("ORNO", batch));

        confirm.NrOfSuccessfullTransactions.ShouldBe(1);
        string orno = confirm.Record["ORNO"];
        orno.ShouldBe("CO000001");
        confirm.Record["MockBatchOrno"].ShouldBe(batch);

        Dictionary<string, string> order = (await client.ExecuteAsync(Program, "GetHead", ("ORNO", orno))).Record;
        order["ORNO"].ShouldBe(orno);
        order["CUNO"].ShouldBe("LAKESIDE");
        order["CUOR"].ShouldBe("WEB-2001");
        order["OREF"].ShouldBe("northwoods");
        order["YREF"].ShouldBe("PO-77");
        order["ORST"].ShouldBe("22");
        order["ORSL"].ShouldBe("22");
        order["MockBatchOrno"].ShouldBe(batch);

        Dictionary<string, string> line = (await client.ExecuteAsync(Program, "GetLine", ("ORNO", orno), ("PONR", "1"))).Record;
        line["ORNO"].ShouldBe(orno);
        line["PONR"].ShouldBe("1");
        line["ITNO"].ShouldBe("STUD-2X4-8");
        line["ITDS"].ShouldBe("Stud 2x4x8");
        line["ORQT"].ShouldBe("40");
        line["ALUN"].ShouldBe("EA");
        line["SAPR"].ShouldBe("3.25");
        line["WHLO"].ShouldBe("WI1");
        line["DWDT"].ShouldBe("20270105");

        ExecuteEnvelopeDocument lines = await client.ExecuteAsync(Program, "LstBatchLine", ("ORNO", batch));
        lines.Single.Records.Count.ShouldBe(2);
        lines.Single.Records.Select(record => record["ITNO"]).ShouldBe(["STUD-2X4-8", "OSB-7-16"]);
        lines.Single.Records.Select(record => record["PONR"]).ShouldBe(["1", "2"]);
    }

    [Fact]
    public async Task Confirming_twice_is_ALREADY_CONFIRMED_and_creates_no_second_order()
    {
        using HttpClient client = await FreshClientAsync();
        string batch = await AddBatchAsync(client);
        await client.ExecuteAsync(Program, "AddBatchLine", ("ORNO", batch), ("ITNO", "A"));
        await client.ExecuteAsync(Program, "Confirm", ("ORNO", batch));

        ExecuteEnvelopeDocument again = await client.ExecuteAsync(Program, "Confirm", ("ORNO", batch));

        again.NrOfFailedTransactions.ShouldBe(1);
        again.Single.ErrorCode.ShouldBe("ALREADY_CONFIRMED");
        again.Single.ErrorField.ShouldBe("ORNO");
        OrdersSnapshotDocument snapshot = await client.GetOrdersAsync();
        snapshot.Orders.Count.ShouldBe(1);
        snapshot.Batches.Single().Status.ShouldBe("Confirmed");
        snapshot.Batches.Single().ConfirmedOrno.ShouldBe(snapshot.Orders.Single().Orno);
    }

    [Fact]
    public async Task Confirming_an_empty_batch_is_EMPTY_BATCH()
    {
        using HttpClient client = await FreshClientAsync();
        string batch = await AddBatchAsync(client);

        ExecuteEnvelopeDocument confirm = await client.ExecuteAsync(Program, "Confirm", ("ORNO", batch));

        confirm.Single.ErrorCode.ShouldBe("EMPTY_BATCH");
        (await client.GetOrdersAsync()).Orders.ShouldBeEmpty();
    }

    [Fact]
    public async Task Confirm_validates_its_input()
    {
        using HttpClient client = await FreshClientAsync();

        ExecuteEnvelopeDocument missing = await client.ExecuteAsync(Program, "Confirm");
        ExecuteEnvelopeDocument unknown = await client.ExecuteAsync(Program, "Confirm", ("ORNO", "B424242"));

        missing.Single.ErrorCode.ShouldBe("MISSING_FIELD");
        missing.Single.ErrorField.ShouldBe("ORNO");
        unknown.Single.ErrorCode.ShouldBe("NOT_FOUND");
    }

    [Fact]
    public async Task GetBatchHead_status_flips_from_05_to_22_on_confirm()
    {
        using HttpClient client = await FreshClientAsync();
        string batch = await AddBatchAsync(client, "BIGBOX", "WEB-3001");
        await client.ExecuteAsync(Program, "AddBatchLine", ("ORNO", batch), ("ITNO", "A"));

        Dictionary<string, string> before = (await client.ExecuteAsync(Program, "GetBatchHead", ("ORNO", batch))).Record;
        await client.ExecuteAsync(Program, "Confirm", ("ORNO", batch));
        Dictionary<string, string> after = (await client.ExecuteAsync(Program, "GetBatchHead", ("ORNO", batch))).Record;

        before["ORST"].ShouldBe("05");
        before["ORSL"].ShouldBe("05");
        before["CUNO"].ShouldBe("BIGBOX");
        before["CUOR"].ShouldBe("WEB-3001");
        after["ORST"].ShouldBe("22");
        after["ORSL"].ShouldBe("22");
    }

    [Fact]
    public async Task Read_transactions_report_missing_and_unknown_keys()
    {
        using HttpClient client = await FreshClientAsync();

        (await client.ExecuteAsync(Program, "GetBatchHead")).Single.ErrorCode.ShouldBe("MISSING_FIELD");
        (await client.ExecuteAsync(Program, "GetBatchHead", ("ORNO", "B000009"))).Single.ErrorCode.ShouldBe("NOT_FOUND");
        (await client.ExecuteAsync(Program, "GetHead")).Single.ErrorCode.ShouldBe("MISSING_FIELD");
        (await client.ExecuteAsync(Program, "GetHead", ("ORNO", "CO000009"))).Single.ErrorCode.ShouldBe("NOT_FOUND");
        (await client.ExecuteAsync(Program, "GetLine", ("ORNO", "CO000009"))).Single.ErrorField.ShouldBe("PONR");
        (await client.ExecuteAsync(Program, "GetLine", ("ORNO", "CO000009"), ("PONR", "1"))).Single.ErrorCode.ShouldBe("NOT_FOUND");
        (await client.ExecuteAsync(Program, "LstBatchLine")).Single.ErrorCode.ShouldBe("MISSING_FIELD");
        (await client.ExecuteAsync(Program, "LstBatchLine", ("ORNO", "B000009"))).Single.ErrorCode.ShouldBe("NOT_FOUND");
    }

    [Fact]
    public async Task GetLine_for_a_line_that_does_not_exist_is_NOT_FOUND()
    {
        using HttpClient client = await FreshClientAsync();
        string batch = await AddBatchAsync(client);
        await client.ExecuteAsync(Program, "AddBatchLine", ("ORNO", batch), ("ITNO", "A"));
        string orno = (await client.ExecuteAsync(Program, "Confirm", ("ORNO", batch))).Record["ORNO"];

        ExecuteEnvelopeDocument line = await client.ExecuteAsync(Program, "GetLine", ("ORNO", orno), ("PONR", "9"));

        line.Single.ErrorCode.ShouldBe("NOT_FOUND");
        line.Single.ErrorField.ShouldBe("PONR");
    }
}
