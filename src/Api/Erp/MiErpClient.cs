using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Polly;

namespace DealerQuoteToOrder.Api.Erp;

/// <summary>Speaks the MI-style execute protocol of the ERP mock over a typed, resilient HTTP client.</summary>
public sealed class MiErpClient(HttpClient http, ErpTokenProvider tokens) : IErpClient
{
    private const string PricingProgram = "MockPricingMI";
    private const string InventoryProgram = "MockInventoryMI";
    private const string OrderProgram = "OIS100MI";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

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
    public async Task ResetAsync(CancellationToken cancellationToken)
    {
        await SendAsync(() => new HttpRequestMessage(HttpMethod.Post, new Uri("/_reset", UriKind.Relative)), cancellationToken);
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
        using HttpResponseMessage response = await SendAsync(() => new HttpRequestMessage(HttpMethod.Get, uri), cancellationToken);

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

    private async Task<HttpResponseMessage> SendAsync(Func<HttpRequestMessage> build, CancellationToken cancellationToken)
    {
        HttpResponseMessage response = await SendOnceAsync(build, cancellationToken);
        if (response.StatusCode != HttpStatusCode.Unauthorized)
        {
            return Checked(response);
        }

        string rejected = response.RequestMessage?.Headers.Authorization?.Parameter ?? string.Empty;
        response.Dispose();
        await tokens.InvalidateAsync(rejected, cancellationToken);
        return Checked(await SendOnceAsync(build, cancellationToken));
    }

    private static HttpResponseMessage Checked(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        HttpStatusCode status = response.StatusCode;
        response.Dispose();
        throw new ErpUnavailableException($"The ERP answered HTTP {(int)status}.");
    }

    private async Task<HttpResponseMessage> SendOnceAsync(Func<HttpRequestMessage> build, CancellationToken cancellationToken)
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
