using System.Diagnostics;
using System.Text.Json;
using DealerQuoteToOrder.Api.Data.Entities;

namespace DealerQuoteToOrder.Api.Erp;

/// <summary>
/// A <see cref="DelegatingHandler"/> that records one <see cref="IntegrationLogEntity"/> per HTTP attempt.
/// It sits after the resilience handler on each ERP client, so a retry produces a row of its own.
/// It never reads the Authorization header or the query string.
/// </summary>
public sealed class IntegrationLogHandler(IntegrationLog log, TimeProvider clock) : DelegatingHandler
{
    /// <summary>Baggage item that carries the web order number of a dispatch.</summary>
    public const string OrderBaggage = "nw.order";

    private const int MaxDetailLength = 500;
    private const string ExecutePrefix = "/M3/m3api-rest/v2/execute/";
    private const string EventsShipPrefix = "/_events/ship/";

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        DateTimeOffset at = clock.GetUtcNow();
        long started = Stopwatch.GetTimestamp();
        (string program, string transaction, string path) = Classify(request);

        HttpResponseMessage response;
        try
        {
            response = await base.SendAsync(request, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            await WriteAsync(at, started, program, transaction, path, null, IntegrationOutcomes.Timeout, null, "The attempt was cancelled before the ERP answered.");
            throw;
        }
        catch (HttpRequestException exception)
        {
            await WriteAsync(at, started, program, transaction, path, null, IntegrationOutcomes.Unavailable, null, exception.Message);
            throw;
        }

        int status = (int)response.StatusCode;
        if (!response.IsSuccessStatusCode)
        {
            await WriteAsync(at, started, program, transaction, path, status, IntegrationOutcomes.Unavailable, null, $"The ERP answered HTTP {status}.");
            return response;
        }

        if (!path.StartsWith(ExecutePrefix, StringComparison.Ordinal))
        {
            await WriteAsync(at, started, program, transaction, path, status, IntegrationOutcomes.Ok, null, null);
            return response;
        }

        string body;
        try
        {
            await response.Content.LoadIntoBufferAsync(cancellationToken);
            body = await response.Content.ReadAsStringAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            await WriteAsync(at, started, program, transaction, path, status, IntegrationOutcomes.Timeout, null, "The attempt was cancelled while the ERP answer was being read.");
            throw;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            await WriteAsync(at, started, program, transaction, path, status, IntegrationOutcomes.Unavailable, null, exception.Message);
            throw;
        }

        (string outcome, string? errorCode, string? detail) = ReadEnvelope(body);
        await WriteAsync(at, started, program, transaction, path, status, outcome, errorCode, detail);
        return response;
    }

    private static (string Program, string Transaction, string Path) Classify(HttpRequestMessage request)
    {
        string path = request.RequestUri?.AbsolutePath ?? string.Empty;
        if (path.StartsWith(ExecutePrefix, StringComparison.Ordinal))
        {
            string[] parts = path[ExecutePrefix.Length..].Split('/');
            return (parts[0], parts.Length > 1 ? parts[1] : string.Empty, path);
        }

        if (path.StartsWith(EventsShipPrefix, StringComparison.Ordinal))
        {
            return ("inspection", "shipOrder", path);
        }

        bool reads = request.Method == HttpMethod.Get;
        return path switch
        {
            "/oauth/token" => ("oauth", "token", path),
            "/_chaos" => ("chaos", reads ? "getChaos" : "setChaos", path),
            "/_orders" => ("inspection", "listOrders", path),
            "/_reset" => ("inspection", "reset", path),
            _ => ("inspection", path.TrimStart('/'), path),
        };
    }

    private static (string Outcome, string? ErrorCode, string? Detail) ReadEnvelope(string body)
    {
        try
        {
            using JsonDocument json = JsonDocument.Parse(body);
            JsonElement root = json.RootElement;
            if (root.TryGetProperty("nrOfFailedTransactions", out JsonElement failed) && failed.TryGetInt32(out int count) && count > 0
                && root.TryGetProperty("results", out JsonElement results) && results.GetArrayLength() > 0)
            {
                JsonElement result = results[0];
                string? code = result.TryGetProperty("errorCode", out JsonElement codeElement) ? codeElement.GetString() : null;
                string? message = result.TryGetProperty("errorMessage", out JsonElement messageElement) ? messageElement.GetString() : null;
                return (IntegrationOutcomes.Error, code ?? "ERROR", message);
            }

            return (IntegrationOutcomes.Ok, null, null);
        }
        catch (JsonException)
        {
            return (IntegrationOutcomes.Unavailable, null, "The ERP answer is not valid JSON.");
        }
    }

    private Task WriteAsync(DateTimeOffset at, long started, string program, string transaction, string path, int? status, string outcome, string? errorCode, string? detail)
    {
        Activity? activity = Activity.Current;
        return log.WriteAsync(new IntegrationLogEntity
        {
            At = at,
            Direction = IntegrationLogEntity.ApiToErp,
            Program = program,
            Transaction = transaction,
            Path = path,
            StatusCode = status,
            Outcome = outcome,
            ErrorCode = errorCode,
            Detail = OneLine(detail),
            DurationMs = (int)Stopwatch.GetElapsedTime(started).TotalMilliseconds,
            TraceId = activity?.TraceId.ToString() ?? ActivityTraceId.CreateRandom().ToString(),
            SpanId = activity?.SpanId.ToString(),
            WebOrderNumber = activity?.GetBaggageItem(OrderBaggage),
        });
    }

    private static string? OneLine(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        string line = text.ReplaceLineEndings(" ").Trim();
        return line.Length <= MaxDetailLength ? line : line[..MaxDetailLength];
    }
}
