using System.Net;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.MockErp;

public sealed class BatchLookupTests(MockErpFactory factory) : IClassFixture<MockErpFactory>
{
    private const string Program = "OIS100MI";

    private async Task<HttpClient> FreshClientAsync()
    {
        HttpClient client = await factory.CreateAuthorizedClientAsync();
        using HttpResponseMessage reset = await client.PostResetAsync();
        reset.StatusCode.ShouldBe(HttpStatusCode.OK);
        return client;
    }

    [Fact]
    public async Task MockLstBatchHeadByRef_lists_every_batch_with_the_reference_newest_first()
    {
        using HttpClient client = await FreshClientAsync();
        string older = (await client.ExecuteAsync(Program, "AddBatchHead", ("CUNO", "HOMETOWN"), ("CUOR", "W-000007"), ("YREF", "PO-1"))).Record["ORNO"];
        await client.ExecuteAsync(Program, "AddBatchHead", ("CUNO", "HOMETOWN"), ("CUOR", "W-000008"));
        string newer = (await client.ExecuteAsync(Program, "AddBatchHead", ("CUNO", "HOMETOWN"), ("CUOR", "W-000007"), ("YREF", "PO-1"))).Record["ORNO"];

        ExecuteEnvelopeDocument found = await client.ExecuteAsync(Program, "MockLstBatchHeadByRef", ("CUOR", "W-000007"));

        found.Single.Records.Select(record => record["ORNO"]).ShouldBe([newer, older]);
        Dictionary<string, string> first = found.Single.Records[0];
        first["ORST"].ShouldBe("05");
        first["CUNO"].ShouldBe("HOMETOWN");
        first["CUOR"].ShouldBe("W-000007");
        first["YREF"].ShouldBe("PO-1");
        first["MockConfirmedOrno"].ShouldBeEmpty();
    }

    [Fact]
    public async Task MockLstBatchHeadByRef_reports_the_confirmed_order_and_returns_no_records_for_an_unknown_reference()
    {
        using HttpClient client = await FreshClientAsync();
        string batch = (await client.ExecuteAsync(Program, "AddBatchHead", ("CUNO", "LAKESIDE"), ("CUOR", "W-000009"))).Record["ORNO"];
        await client.ExecuteAsync(Program, "AddBatchLine", ("ORNO", batch), ("ITNO", "A"));
        string order = (await client.ExecuteAsync(Program, "Confirm", ("ORNO", batch))).Record["ORNO"];

        ExecuteEnvelopeDocument found = await client.ExecuteAsync(Program, "MockLstBatchHeadByRef", ("CUOR", "W-000009"));
        ExecuteEnvelopeDocument none = await client.ExecuteAsync(Program, "MockLstBatchHeadByRef", ("CUOR", "W-999999"));

        found.Record["ORST"].ShouldBe("22");
        found.Record["MockConfirmedOrno"].ShouldBe(order);
        none.NrOfSuccessfullTransactions.ShouldBe(1);
        none.Single.Records.ShouldBeEmpty();
    }

    [Fact]
    public async Task MockLstBatchHeadByRef_requires_CUOR()
    {
        using HttpClient client = await FreshClientAsync();

        ExecuteEnvelopeDocument missing = await client.ExecuteAsync(Program, "MockLstBatchHeadByRef");

        missing.NrOfFailedTransactions.ShouldBe(1);
        missing.Single.ErrorCode.ShouldBe("MISSING_FIELD");
        missing.Single.ErrorField.ShouldBe("CUOR");
    }

    [Fact]
    public async Task GetBatchHead_returns_MockConfirmedOrno_empty_while_open_and_the_order_once_confirmed()
    {
        using HttpClient client = await FreshClientAsync();
        string batch = (await client.ExecuteAsync(Program, "AddBatchHead", ("CUNO", "HOMETOWN"))).Record["ORNO"];
        await client.ExecuteAsync(Program, "AddBatchLine", ("ORNO", batch), ("ITNO", "A"));

        ExecuteEnvelopeDocument open = await client.ExecuteAsync(Program, "GetBatchHead", ("ORNO", batch));
        string order = (await client.ExecuteAsync(Program, "Confirm", ("ORNO", batch))).Record["ORNO"];
        ExecuteEnvelopeDocument confirmed = await client.ExecuteAsync(Program, "GetBatchHead", ("ORNO", batch));

        open.Record["ORST"].ShouldBe("05");
        open.Record["MockConfirmedOrno"].ShouldBeEmpty();
        confirmed.Record["ORST"].ShouldBe("22");
        confirmed.Record["MockConfirmedOrno"].ShouldBe(order);
    }

    [Fact]
    public async Task AddBatchLine_stores_CUOR_and_LstBatchLine_GetLine_and_the_snapshot_return_it()
    {
        using HttpClient client = await FreshClientAsync();
        string batch = (await client.ExecuteAsync(Program, "AddBatchHead", ("CUNO", "HOMETOWN"), ("CUOR", "W-000010"))).Record["ORNO"];
        await client.ExecuteAsync(Program, "AddBatchLine", ("ORNO", batch), ("ITNO", "A"), ("CUOR", "W-000010/1"));
        await client.ExecuteAsync(Program, "AddBatchLine", ("ORNO", batch), ("ITNO", "B"));
        string order = (await client.ExecuteAsync(Program, "Confirm", ("ORNO", batch))).Record["ORNO"];

        ExecuteEnvelopeDocument lines = await client.ExecuteAsync(Program, "LstBatchLine", ("ORNO", batch));
        ExecuteEnvelopeDocument line = await client.ExecuteAsync(Program, "GetLine", ("ORNO", order), ("PONR", "1"));
        OrdersSnapshotDocument snapshot = await client.GetOrdersAsync();

        lines.Single.Records.Select(record => record["CUOR"]).ShouldBe(["W-000010/1", string.Empty]);
        line.Record["CUOR"].ShouldBe("W-000010/1");
        snapshot.Batches.Single().Lines.Select(candidate => candidate.Cuor).ShouldBe(["W-000010/1", null]);
        snapshot.Orders.Single().Lines.Select(candidate => candidate.Cuor).ShouldBe(["W-000010/1", null]);
    }
}
