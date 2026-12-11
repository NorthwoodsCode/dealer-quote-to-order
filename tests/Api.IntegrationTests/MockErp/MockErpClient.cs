using System.Net;
using System.Net.Http.Json;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.MockErp;

/// <summary>Wire shape of one result inside the MockErp execute envelope.</summary>
public sealed record ExecuteResultDocument(
    string Transaction,
    List<Dictionary<string, string>> Records,
    string? ErrorMessage,
    string? ErrorCode,
    string? ErrorField);

/// <summary>Wire shape of the MockErp execute envelope.</summary>
public sealed record ExecuteEnvelopeDocument(
    string Program,
    string Transaction,
    List<ExecuteResultDocument> Results,
    int NrOfSuccessfullTransactions,
    int NrOfFailedTransactions,
    int NrOfNotProcessedTransactions,
    bool WasTerminated)
{
    /// <summary>The single result every transaction call returns.</summary>
    public ExecuteResultDocument Single => Results.ShouldHaveSingleItem();

    /// <summary>The first record of the single result.</summary>
    public Dictionary<string, string> Record => Single.Records.ShouldHaveSingleItem();
}

/// <summary>Wire shape of a batch line in the inspection snapshot.</summary>
public sealed record BatchLineDocument(string Ponr, string Itno, string? Itds, string Orqt, string Alun, string Sapr, string Whlo, string? Dwdt, string? Cuor = null);

/// <summary>Wire shape of a batch in the inspection snapshot.</summary>
public sealed record BatchDocument(string Orno, string Status, string Cuno, string? Cuor, string? ConfirmedOrno, List<BatchLineDocument> Lines);

/// <summary>Wire shape of a confirmed order in the inspection snapshot.</summary>
public sealed record ConfirmedOrderDocument(string Orno, string BatchOrno, string Cuno, string? Cuor, string? Yref, string? Oref, string Orst, string Orsl, List<BatchLineDocument> Lines);

/// <summary>Wire shape of the inspection snapshot.</summary>
public sealed record OrdersSnapshotDocument(List<BatchDocument> Batches, List<ConfirmedOrderDocument> Orders);

/// <summary>Wire shape of <c>ChaosSettings</c> in the MockErp contract.</summary>
public sealed record ChaosDocument(int LatencyMs, double ErrorRate, bool Down, bool TimeoutAfterCommit);

/// <summary>Wire shape of the reset result.</summary>
public sealed record ResetCountsDocument(int Batches, int Orders);

/// <summary>Helpers shared by the MockErp execute tests: token acquisition and transaction calls.</summary>
public static class MockErpClient
{
    /// <summary>Creates a client that already carries a bearer token from the password grant.</summary>
    public static async Task<HttpClient> CreateAuthorizedClientAsync(this MockErpFactory factory)
    {
        HttpClient client = factory.CreateClient();
        using FormUrlEncodedContent form = new(new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["username"] = MockErpFactory.ServiceUser,
            ["password"] = MockErpFactory.ServicePassword,
            ["client_id"] = MockErpFactory.ClientId,
            ["client_secret"] = MockErpFactory.ClientSecret,
        });
        using HttpResponseMessage response = await client.PostAsync(new Uri("/oauth/token", UriKind.Relative), form, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        TokenDocument token = await response.ReadAsync<TokenDocument>();
        client.UseBearer(token.AccessToken);
        return client;
    }

    /// <summary>Calls one transaction with the given query inputs and reads the envelope; the HTTP status must be 200.</summary>
    public static async Task<ExecuteEnvelopeDocument> ExecuteAsync(this HttpClient client, string program, string transaction, params (string Name, string Value)[] inputs)
    {
        using HttpResponseMessage response = await client.SendExecuteAsync(program, transaction, inputs);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.ReadAsync<ExecuteEnvelopeDocument>();
    }

    /// <summary>Calls one transaction and returns the raw response.</summary>
    public static Task<HttpResponseMessage> SendExecuteAsync(this HttpClient client, string program, string transaction, params (string Name, string Value)[] inputs)
    {
        string query = string.Join('&', inputs.Select(input => $"{Uri.EscapeDataString(input.Name)}={Uri.EscapeDataString(input.Value)}"));
        Uri uri = new($"/M3/m3api-rest/v2/execute/{program}/{transaction}{(query.Length == 0 ? string.Empty : "?" + query)}", UriKind.Relative);
        return client.GetAsync(uri, TestContext.Current.CancellationToken);
    }

    /// <summary>Reads the inspection snapshot.</summary>
    public static async Task<OrdersSnapshotDocument> GetOrdersAsync(this HttpClient client)
    {
        using HttpResponseMessage response = await client.GetAsync(new Uri("/_orders", UriKind.Relative), TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.ReadAsync<OrdersSnapshotDocument>();
    }

    /// <summary>Posts the reset.</summary>
    public static Task<HttpResponseMessage> PostResetAsync(this HttpClient client) =>
        client.PostAsync(new Uri("/_reset", UriKind.Relative), content: null, TestContext.Current.CancellationToken);

    /// <summary>Reads the chaos settings.</summary>
    public static async Task<ChaosDocument> GetChaosAsync(this HttpClient client)
    {
        using HttpResponseMessage response = await client.GetAsync(new Uri("/_chaos", UriKind.Relative), TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.ReadAsync<ChaosDocument>();
    }

    /// <summary>Posts a partial chaos change as JSON and returns the raw response.</summary>
    public static Task<HttpResponseMessage> PostChaosAsync(this HttpClient client, object change) =>
        client.PostAsJsonAsync(new Uri("/_chaos", UriKind.Relative), change, TestContext.Current.CancellationToken);

    /// <summary>Posts a chaos change that must be accepted and returns the settings after it.</summary>
    public static async Task<ChaosDocument> SetChaosAsync(this HttpClient client, object change)
    {
        using HttpResponseMessage response = await client.PostChaosAsync(change);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.ReadAsync<ChaosDocument>();
    }
}
