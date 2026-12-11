using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using Polly;

namespace DealerQuoteToOrder.Api.Erp;

/// <summary>
/// Speaks the MI-style execute protocol of the ERP mock. Reads go through the <see cref="ErpClientNames.Read"/> client
/// (short budget, retry, circuit breaker), writes through <see cref="ErpClientNames.Write"/> (never retried).
/// </summary>
public sealed class MiErpClient(IHttpClientFactory httpClients, ErpTokenProvider tokens) : IErpClient
{
    private const string PricingProgram = "MockPricingMI";
    private const string InventoryProgram = "MockInventoryMI";
    private const string OrderProgram = "OIS100MI";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly JsonSerializerOptions WriteOptions = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };
    private static readonly HashSet<string> WriteTransactions = new(["AddBatchHead", "AddBatchLine", "Confirm"], StringComparer.Ordinal);

    /// <inheritdoc />
    public async Task<ErpPrice> GetPriceAsync(string customerId, string productId, string uom, int qty, CancellationToken cancellationToken)
    {
        Record record = (await ExecuteAsync(
            PricingProgram,
            "MockGetPrice",
            [("CUNO", customerId), ("ITNO", productId), ("ALUN", uom), ("ORQT", Format(qty))],
            cancellationToken)).Single();
        return new ErpPrice(
            productId,
            uom,
            qty,
            ParseDecimal(record, "SAPR"),
            ParseDecimal(record, "LNAM"),
            ParseDecimal(record, "MockListPrice"),
            Field(record, "CUCD"));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ErpPriceBreak>> ListPriceBreaksAsync(string customerId, string productId, string uom, CancellationToken cancellationToken)
    {
        IReadOnlyList<Record> records = await ExecuteAsync(
            PricingProgram,
            "MockLstPriceBreak",
            [("CUNO", customerId), ("ITNO", productId), ("ALUN", uom)],
            cancellationToken);
        return [.. records.Select(record => new ErpPriceBreak(ParseInt(record, "ORQT"), ParseDecimal(record, "SAPR"))).OrderBy(priceBreak => priceBreak.MinQty)];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ErpStock>> GetAvailabilityAsync(string productId, CancellationToken cancellationToken)
    {
        IReadOnlyList<Record> records = await ExecuteAsync(InventoryProgram, "MockGetAvailability", [("ITNO", productId)], cancellationToken);
        return [.. records.Select(record => new ErpStock(Field(record, "WHLO"), ParseInt(record, "MockAvailableQty"), Field(record, "ALUN")))];
    }

    /// <inheritdoc />
    public async Task<string> AddBatchHeadAsync(ErpBatchHead head, CancellationToken cancellationToken)
    {
        List<(string, string)> inputs =
        [
            ("CUNO", head.CustomerId),
            ("CUOR", head.WebOrderNumber),
            ("YREF", head.PoNumber),
            ("ADID", head.ShipToId),
            ("WHLO", head.WarehouseId),
            ("CUCD", head.Currency),
        ];
        if (!string.IsNullOrWhiteSpace(head.JobName))
        {
            inputs.Add(("OREF", head.JobName));
        }

        return Field((await ExecuteAsync(OrderProgram, "AddBatchHead", inputs, cancellationToken)).Single(), "ORNO");
    }

    /// <inheritdoc />
    public async Task<string> AddBatchLineAsync(string batchNumber, ErpBatchLine line, CancellationToken cancellationToken)
    {
        Record record = (await ExecuteAsync(
            OrderProgram,
            "AddBatchLine",
            [
                ("ORNO", batchNumber),
                ("ITNO", line.ProductId),
                ("ORQT", Format(line.Qty)),
                ("ALUN", line.Uom),
                ("SAPR", line.UnitPrice.ToString("0.00", CultureInfo.InvariantCulture)),
                ("ITDS", line.ProductName),
                ("CUOR", line.Reference),
            ],
            cancellationToken)).Single();
        return Field(record, "PONR");
    }

    /// <inheritdoc />
    public async Task<string> ConfirmAsync(string batchNumber, CancellationToken cancellationToken) =>
        Field((await ExecuteAsync(OrderProgram, "Confirm", [("ORNO", batchNumber)], cancellationToken)).Single(), "ORNO");

    /// <inheritdoc />
    public async Task<ErpHead> GetHeadAsync(string orderNumber, CancellationToken cancellationToken)
    {
        Record record = (await ExecuteAsync(OrderProgram, "GetHead", [("ORNO", orderNumber)], cancellationToken)).Single();
        record.TryGetValue("CUOR", out string? reference);
        return new ErpHead(Field(record, "ORNO"), Field(record, "CUNO"), string.IsNullOrEmpty(reference) ? null : reference, Field(record, "ORST"));
    }

    /// <inheritdoc />
    public async Task<ErpBatchStatus> GetBatchHeadAsync(string batchNumber, CancellationToken cancellationToken) =>
        ToStatus((await ExecuteAsync(OrderProgram, "GetBatchHead", [("ORNO", batchNumber)], cancellationToken)).Single());

    /// <inheritdoc />
    public async Task<IReadOnlyList<ErpBatchStatus>> ListBatchHeadsByReferenceAsync(string reference, CancellationToken cancellationToken) =>
        [.. (await ExecuteAsync(OrderProgram, "MockLstBatchHeadByRef", [("CUOR", reference)], cancellationToken)).Select(ToStatus)];

    /// <inheritdoc />
    public async Task<IReadOnlyList<ErpBatchLineRef>> ListBatchLinesAsync(string batchNumber, CancellationToken cancellationToken)
    {
        IReadOnlyList<Record> records = await ExecuteAsync(OrderProgram, "LstBatchLine", [("ORNO", batchNumber)], cancellationToken);
        return [.. records.Select(record => new ErpBatchLineRef(Field(record, "PONR"), Field(record, "ITNO"), ParseInt(record, "ORQT"), Optional(record, "CUOR")))];
    }

    /// <inheritdoc />
    public async Task<ChaosSettings> GetChaosAsync(CancellationToken cancellationToken) =>
        await ReadJsonAsync<ChaosSettings>(() => new HttpRequestMessage(HttpMethod.Get, new Uri("/_chaos", UriKind.Relative)), ErpClientNames.Read, cancellationToken);

    /// <inheritdoc />
    public async Task<ChaosSettings> SetChaosAsync(ChaosSettings change, CancellationToken cancellationToken) =>
        await ReadJsonAsync<ChaosSettings>(
            () => new HttpRequestMessage(HttpMethod.Post, new Uri("/_chaos", UriKind.Relative)) { Content = JsonContent.Create(change, options: WriteOptions) },
            ErpClientNames.Write,
            cancellationToken);

    /// <inheritdoc />
    public async Task<ErpOrdersSnapshot> GetOrdersSnapshotAsync(CancellationToken cancellationToken) =>
        await ReadJsonAsync<ErpOrdersSnapshot>(() => new HttpRequestMessage(HttpMethod.Get, new Uri("/_orders", UriKind.Relative)), ErpClientNames.Read, cancellationToken);

    /// <inheritdoc />
    public async Task<ErpShipOutcome> ShipOrderAsync(string orderNumber, ErpShipRequest request, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await SendAsync(
            ErpClientNames.Write,
            () => new HttpRequestMessage(HttpMethod.Post, new Uri($"/_events/ship/{Uri.EscapeDataString(orderNumber)}", UriKind.Relative)) { Content = JsonContent.Create(request, options: WriteOptions) },
            cancellationToken,
            HttpStatusCode.NotFound,
            HttpStatusCode.Conflict,
            HttpStatusCode.BadGateway);
        switch (response.StatusCode)
        {
            case HttpStatusCode.NotFound:
                throw new ErpBusinessException("NOT_FOUND", $"The ERP holds no confirmed order {orderNumber}.", "orderNo");
            case HttpStatusCode.Conflict:
                throw new ErpBusinessException("ALREADY_SHIPPED", $"Order {orderNumber} has already shipped.", "orderNo");
            case HttpStatusCode.BadGateway:
                throw new ErpUnavailableException(await ProblemDetailAsync(response, cancellationToken));
        }

        try
        {
            return await response.Content.ReadFromJsonAsync<ErpShipOutcome>(JsonOptions, cancellationToken)
                ?? throw new ErpUnavailableException("The ERP answer is empty.");
        }
        catch (JsonException exception)
        {
            throw new ErpUnavailableException("The ERP answer is not valid JSON.", exception);
        }
    }

    /// <inheritdoc />
    public async Task ResetAsync(CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await SendAsync(ErpClientNames.Write, () => new HttpRequestMessage(HttpMethod.Post, new Uri("/_reset", UriKind.Relative)), cancellationToken);
    }

    private static ErpBatchStatus ToStatus(Record record) =>
        new(Field(record, "ORNO"), Field(record, "ORST"), Optional(record, "CUOR"), Optional(record, "MockConfirmedOrno"));

    private static string? Optional(Record record, string name) =>
        record.TryGetValue(name, out string? value) && !string.IsNullOrEmpty(value) ? value : null;

    private async Task<T> ReadJsonAsync<T>(Func<HttpRequestMessage> build, string clientName, CancellationToken cancellationToken)
        where T : class
    {
        using HttpResponseMessage response = await SendAsync(clientName, build, cancellationToken);
        try
        {
            return await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken)
                ?? throw new ErpUnavailableException("The ERP answer is empty.");
        }
        catch (JsonException exception)
        {
            throw new ErpUnavailableException("The ERP answer is not valid JSON.", exception);
        }
    }

    private static string Format(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Field(Record record, string name) =>
        record.TryGetValue(name, out string? value)
            ? value
            : throw new ErpUnavailableException($"The ERP answer has no field {name}.");

    private static decimal ParseDecimal(Record record, string name) =>
        decimal.TryParse(Field(record, name), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal value)
            ? value
            : throw new ErpUnavailableException($"The ERP field {name} is not a number.");

    private static int ParseInt(Record record, string name) =>
        int.TryParse(Field(record, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
            ? value
            : throw new ErpUnavailableException($"The ERP field {name} is not a whole number.");

    private async Task<IReadOnlyList<Record>> ExecuteAsync(string program, string transaction, IReadOnlyList<(string Name, string Value)> inputs, CancellationToken cancellationToken)
    {
        string query = string.Join('&', inputs.Select(input => $"{Uri.EscapeDataString(input.Name)}={Uri.EscapeDataString(input.Value)}"));
        Uri uri = new($"/M3/m3api-rest/v2/execute/{program}/{transaction}?{query}", UriKind.Relative);
        string clientName = WriteTransactions.Contains(transaction) ? ErpClientNames.Write : ErpClientNames.Read;
        using HttpResponseMessage response = await SendAsync(clientName, () => new HttpRequestMessage(HttpMethod.Get, uri), cancellationToken);

        Envelope? envelope;
        try
        {
            envelope = await response.Content.ReadFromJsonAsync<Envelope>(JsonOptions, cancellationToken);
        }
        catch (JsonException exception)
        {
            throw new ErpUnavailableException("The ERP answer is not valid JSON.", exception);
        }

        EnvelopeResult result = envelope?.Results?.FirstOrDefault()
            ?? throw new ErpUnavailableException("The ERP answer has no result.");
        if (envelope!.NrOfFailedTransactions > 0)
        {
            throw new ErpBusinessException(result.ErrorCode ?? "ERROR", result.ErrorMessage ?? "The ERP rejected the call.", result.ErrorField);
        }

        return result.Records ?? [];
    }

    private static async Task<string> ProblemDetailAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            using JsonDocument problem = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            if (problem.RootElement.TryGetProperty("detail", out JsonElement detail) && detail.GetString() is { Length: > 0 } text)
            {
                return text;
            }
        }
        catch (JsonException)
        {
        }

        return "The ERP answered HTTP 502.";
    }

    private async Task<HttpResponseMessage> SendAsync(string clientName, Func<HttpRequestMessage> build, CancellationToken cancellationToken, params HttpStatusCode[] alsoAccept)
    {
        HttpClient http = httpClients.CreateClient(clientName);
        HttpResponseMessage response = await SendOnceAsync(http, build, cancellationToken);
        if (response.StatusCode != HttpStatusCode.Unauthorized)
        {
            return Checked(response, alsoAccept);
        }

        string rejected = response.RequestMessage?.Headers.Authorization?.Parameter ?? string.Empty;
        response.Dispose();
        await tokens.InvalidateAsync(rejected, cancellationToken);
        return Checked(await SendOnceAsync(http, build, cancellationToken), alsoAccept);
    }

    private static HttpResponseMessage Checked(HttpResponseMessage response, HttpStatusCode[] alsoAccept)
    {
        if (response.IsSuccessStatusCode || alsoAccept.Contains(response.StatusCode))
        {
            return response;
        }

        HttpStatusCode status = response.StatusCode;
        response.Dispose();
        throw new ErpUnavailableException($"The ERP answered HTTP {(int)status}.");
    }

    private async Task<HttpResponseMessage> SendOnceAsync(HttpClient http, Func<HttpRequestMessage> build, CancellationToken cancellationToken)
    {
        string token = await tokens.GetTokenAsync(cancellationToken);
        using HttpRequestMessage request = build();
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        try
        {
            return await http.SendAsync(request, cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException or ExecutionRejectedException
            && !cancellationToken.IsCancellationRequested)
        {
            throw new ErpUnavailableException("The ERP did not answer.", exception);
        }
    }

    private sealed record Envelope(int NrOfFailedTransactions, List<EnvelopeResult>? Results);

    private sealed record EnvelopeResult(List<Record>? Records, string? ErrorMessage, string? ErrorCode, string? ErrorField);

    private sealed class Record : Dictionary<string, string>
    {
    }
}
