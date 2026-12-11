using System.Net;
using System.Text.Json;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.MockErp;

public sealed class InspectionTests(MockErpFactory factory) : IClassFixture<MockErpFactory>
{
    [Fact]
    public async Task Orders_without_a_token_is_401_problem_json()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(new Uri("/_orders", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await response.ReadProblemAsync();
    }

    [Fact]
    public async Task Reset_without_a_token_is_401_problem_json()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.PostResetAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await response.ReadProblemAsync();
    }

    [Fact]
    public async Task The_snapshot_lists_batches_and_orders_separately_with_lower_case_names()
    {
        using HttpClient client = await factory.CreateAuthorizedClientAsync();
        (await client.PostResetAsync()).Dispose();
        ExecuteEnvelopeDocument head = await client.ExecuteAsync("OIS100MI", "AddBatchHead", ("CUNO", "HOMETOWN"), ("CUOR", "WEB-9"));
        string batch = head.Record["ORNO"];
        await client.ExecuteAsync("OIS100MI", "AddBatchLine", ("ORNO", batch), ("ITNO", "A"));
        await client.ExecuteAsync("OIS100MI", "AddBatchHead", ("CUNO", "BIGBOX"));
        await client.ExecuteAsync("OIS100MI", "Confirm", ("ORNO", batch));

        using HttpResponseMessage response = await client.GetAsync(new Uri("/_orders", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        JsonElement batches = json.RootElement.GetProperty("batches");
        batches.GetArrayLength().ShouldBe(2);
        batches[0].GetProperty("orno").GetString().ShouldBe(batch);
        batches[0].GetProperty("status").GetString().ShouldBe("Confirmed");
        batches[0].GetProperty("confirmedOrno").GetString().ShouldBe("CO000001");
        batches[0].GetProperty("lines")[0].GetProperty("ponr").GetString().ShouldBe("1");
        batches[1].GetProperty("status").GetString().ShouldBe("Open");
        JsonElement orders = json.RootElement.GetProperty("orders");
        orders.GetArrayLength().ShouldBe(1);
        orders[0].GetProperty("orno").GetString().ShouldBe("CO000001");
        orders[0].GetProperty("batchOrno").GetString().ShouldBe(batch);
        orders[0].GetProperty("orst").GetString().ShouldBe("22");
        orders[0].GetProperty("orsl").GetString().ShouldBe("22");
    }

    [Fact]
    public async Task Reset_empties_the_snapshot_restarts_the_sequences_and_keeps_tokens()
    {
        using HttpClient client = await factory.CreateAuthorizedClientAsync();
        ExecuteEnvelopeDocument head = await client.ExecuteAsync("OIS100MI", "AddBatchHead", ("CUNO", "HOMETOWN"));
        await client.ExecuteAsync("OIS100MI", "AddBatchLine", ("ORNO", head.Record["ORNO"]), ("ITNO", "A"));
        await client.ExecuteAsync("OIS100MI", "Confirm", ("ORNO", head.Record["ORNO"]));

        using HttpResponseMessage reset = await client.PostResetAsync();

        reset.StatusCode.ShouldBe(HttpStatusCode.OK);
        ResetCountsDocument counts = await reset.ReadAsync<ResetCountsDocument>();
        counts.ShouldBe(new ResetCountsDocument(0, 0));
        OrdersSnapshotDocument snapshot = await client.GetOrdersAsync();
        snapshot.Batches.ShouldBeEmpty();
        snapshot.Orders.ShouldBeEmpty();
        ExecuteEnvelopeDocument next = await client.ExecuteAsync("OIS100MI", "AddBatchHead", ("CUNO", "HOMETOWN"));
        next.Record["ORNO"].ShouldBe("B000001");
    }

    [Fact]
    public async Task Records_are_string_valued_json()
    {
        using HttpClient client = await factory.CreateAuthorizedClientAsync();
        ExecuteEnvelopeDocument head = await client.ExecuteAsync("OIS100MI", "AddBatchHead", ("CUNO", "HOMETOWN"));
        await client.ExecuteAsync("OIS100MI", "AddBatchLine", ("ORNO", head.Record["ORNO"]), ("ITNO", "A"), ("ORQT", "3"));

        using HttpResponseMessage response = await client.SendExecuteAsync("OIS100MI", "LstBatchLine", ("ORNO", head.Record["ORNO"]));

        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        JsonElement record = json.RootElement.GetProperty("results")[0].GetProperty("records")[0];
        foreach (JsonProperty property in record.EnumerateObject())
        {
            property.Value.ValueKind.ShouldBe(JsonValueKind.String, property.Name);
        }

        json.RootElement.GetProperty("results")[0].TryGetProperty("errorCode", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task Concurrent_batch_creation_hands_out_unique_numbers()
    {
        using HttpClient client = await factory.CreateAuthorizedClientAsync();
        (await client.PostResetAsync()).Dispose();

        ExecuteEnvelopeDocument[] heads = await Task.WhenAll(Enumerable.Range(0, 25).Select(_ => client.ExecuteAsync("OIS100MI", "AddBatchHead", ("CUNO", "HOMETOWN"))));

        heads.Select(head => head.Record["ORNO"]).Distinct().Count().ShouldBe(25);
        (await client.GetOrdersAsync()).Batches.Count.ShouldBe(25);
    }

    [Fact]
    public async Task The_landing_page_lists_the_execute_and_inspection_routes()
    {
        using HttpClient client = factory.CreateClient();

        string html = await client.GetStringAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);

        html.ShouldContain("/M3/m3api-rest/v2/execute/{program}/{transaction}");
        html.ShouldContain("GET /_orders");
        html.ShouldContain("POST /_reset");
    }
}
