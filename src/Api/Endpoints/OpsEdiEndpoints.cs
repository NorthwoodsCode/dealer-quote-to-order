using System.Globalization;
using System.Text.RegularExpressions;
using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Edi;
using DealerQuoteToOrder.Api.Http;
using DealerQuoteToOrder.Domain.Orders;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DealerQuoteToOrder.Api.Endpoints;

/// <summary>EDI routes of the ops console under <c>/api/v1/ops/edi</c>: the document list and detail, the variance report, the reconciliation and the inbox drop.</summary>
public static partial class OpsEdiEndpoints
{
    private const int DefaultLimit = 100;
    private const int MaxLimit = 500;
    private const int MaxPartnerIdLength = 32;
    private const int MaxContentLength = 65536;
    private const int MaxFileNameLength = 64;

    private static readonly string[] InboxExtensions = [".edi", ".x12", ".txt", ".850"];

    /// <summary>Maps the routes onto the ops group.</summary>
    public static RouteGroupBuilder MapOpsEdi(this RouteGroupBuilder group)
    {
        group.MapGet("/edi/documents", ListAsync).WithName("listEdiDocuments");
        group.MapGet("/edi/documents/{id:int}", GetAsync).WithName("getEdiDocument");
        group.MapGet("/edi/variance-report", VarianceAsync).WithName("getEdiVarianceReport");
        group.MapGet("/edi/reconciliation", ReconciliationAsync).WithName("getEdiReconciliation");
        group.MapPost("/edi/inbox/{partnerId}", DropAsync).WithName("dropEdiDocument");
        return group;
    }

    private static async Task<Results<Ok<List<EdiDocumentSummaryResponse>>, ValidationProblem>> ListAsync(
        string? partnerId,
        string? direction,
        string? type,
        string? status,
        string? webOrderNumber,
        int? limit,
        EdiDocumentReader reader,
        CancellationToken cancellationToken)
    {
        Dictionary<string, string[]> errors = [];
        if (partnerId is { Length: > MaxPartnerIdLength })
        {
            errors["partnerId"] = [$"partnerId has at most {MaxPartnerIdLength} characters."];
        }

        if (direction is not null && direction is not ("inbound" or "outbound"))
        {
            errors["direction"] = ["direction must be inbound or outbound."];
        }

        if (type is not null && !EdiDocumentTypes.All.Contains(type))
        {
            errors["type"] = [$"type must be one of {string.Join(", ", EdiDocumentTypes.All)}."];
        }

        if (status is not null && !EdiDocumentStatuses.All.Contains(status))
        {
            errors["status"] = [$"status must be one of {string.Join(", ", EdiDocumentStatuses.All)}."];
        }

        if (webOrderNumber is not null && !WebOrderNumbers.IsValid(webOrderNumber))
        {
            errors["webOrderNumber"] = ["webOrderNumber must look like W-000001."];
        }

        if (limit is < 1 or > MaxLimit)
        {
            errors["limit"] = [$"limit must be from 1 to {MaxLimit}."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        return TypedResults.Ok(await reader.ListAsync(new EdiDocumentFilter(partnerId, direction, type, status, webOrderNumber, limit ?? DefaultLimit), cancellationToken));
    }

    private static async Task<Results<Ok<EdiDocumentDetailResponse>, ProblemHttpResult>> GetAsync(int id, EdiDocumentReader reader, CancellationToken cancellationToken)
    {
        EdiDocumentDetailResponse? detail = id < 1 ? null : await reader.GetAsync(id, cancellationToken);
        return detail is null ? ProblemResults.NotFound($"No EDI document {id}.") : TypedResults.Ok(detail);
    }

    private static async Task<Results<Ok<List<EdiVarianceRowResponse>>, ValidationProblem, ProblemHttpResult>> VarianceAsync(
        string? partnerId,
        VarianceReport report,
        CancellationToken cancellationToken)
    {
        if (partnerId is { Length: > MaxPartnerIdLength })
        {
            return ProblemResults.Invalid("partnerId", $"partnerId has at most {MaxPartnerIdLength} characters.");
        }

        try
        {
            return TypedResults.Ok(await report.RunAsync(partnerId, cancellationToken));
        }
        catch (VarianceReportNotWrittenException exception)
        {
            return TypedResults.Problem(title: "Report not available", detail: exception.Message, statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    private static async Task<Results<Ok<EdiReconciliationResponse>, ValidationProblem>> ReconciliationAsync(
        string? partnerId,
        int? documentId,
        ReconciliationReader reader,
        CancellationToken cancellationToken)
    {
        Dictionary<string, string[]> errors = [];
        if (partnerId is { Length: > MaxPartnerIdLength })
        {
            errors["partnerId"] = [$"partnerId has at most {MaxPartnerIdLength} characters."];
        }

        if (documentId is < 1)
        {
            errors["documentId"] = ["documentId must be a positive whole number."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        return TypedResults.Ok(await reader.ReadAsync(partnerId, documentId, cancellationToken));
    }

    private static async Task<Results<Accepted<EdiInboxDroppedResponse>, ValidationProblem, ProblemHttpResult>> DropAsync(
        string partnerId,
        EdiInboxDropRequest? request,
        PartnerDirectory partners,
        FixtureCatalog fixtures,
        EdiOptions options,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        Dictionary<string, string[]> errors = [];
        if (partnerId.Length > MaxPartnerIdLength)
        {
            errors["partnerId"] = [$"partnerId has at most {MaxPartnerIdLength} characters."];
        }

        if (request is null || (request.Fixture is null) == (request.Content is null))
        {
            errors["body"] = ["Send exactly one of fixture or content."];
        }
        else
        {
            if (request.Fixture is { Length: 0 or > MaxFileNameLength })
            {
                errors["fixture"] = [$"fixture has 1 to {MaxFileNameLength} characters."];
            }

            if (request.Content is { Length: 0 or > MaxContentLength })
            {
                errors["content"] = [$"content has 1 to {MaxContentLength} characters."];
            }

            if (request.FileName is not null && (request.FileName.Length > MaxFileNameLength || !FileNamePattern().IsMatch(request.FileName)))
            {
                errors["fileName"] = [$"fileName has at most {MaxFileNameLength} letters, digits, dots, underscores and hyphens."];
            }
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        if (partners.Find(partnerId) is null)
        {
            return ProblemResults.NotFound($"No trading partner '{partnerId}'.");
        }

        string? content = request!.Content;
        if (request.Fixture is not null)
        {
            EdiFixtureEntry? fixture = fixtures.Find(request.Fixture);
            if (fixture is null)
            {
                return ProblemResults.NotFound($"No fixture '{request.Fixture}'.");
            }

            content = fixture.Content;
        }

        string stamp = clock.GetUtcNow().UtcDateTime.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
        string fileName = request.FileName ?? $"{stamp}-{request.Fixture ?? "upload"}.edi";
        if (!InboxExtensions.Contains(Path.GetExtension(fileName), StringComparer.OrdinalIgnoreCase))
        {
            fileName += ".edi";
        }

        string folder = options.InboxFolder(partnerId);
        Directory.CreateDirectory(folder);
        string target = Path.Combine(folder, fileName);
        if (File.Exists(target))
        {
            return ProblemResults.Conflict($"The inbox already holds a file named {fileName}.");
        }

        string partial = Path.Combine(folder, $"{fileName}.{Guid.NewGuid():N}.part");
        await File.WriteAllTextAsync(partial, content!, cancellationToken);
        try
        {
            File.Move(partial, target);
        }
        catch (IOException)
        {
            File.Delete(partial);
            return ProblemResults.Conflict($"The inbox already holds a file named {fileName}.");
        }

        return TypedResults.Accepted((string?)null, new EdiInboxDroppedResponse(partnerId, fileName));
    }

    [GeneratedRegex("^[A-Za-z0-9._-]+$")]
    private static partial Regex FileNamePattern();
}
