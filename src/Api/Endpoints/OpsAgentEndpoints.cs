using DealerQuoteToOrder.Api.Agent;
using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Api.Http;
using DealerQuoteToOrder.Api.Security;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Endpoints;

/// <summary>Ops routes for the agent lane under <c>/api/v1/ops/agent</c>: switches, audit log, dealer tokens and replay.</summary>
public static class OpsAgentEndpoints
{
    private const int DefaultLimit = 100;
    private const int MaxLimit = 500;
    private const int MaxCustomerIdLength = 32;
    private const int MaxTaskIdLength = 64;

    /// <summary>Maps the agent ops routes onto the ops group, which already requires the ops role.</summary>
    public static RouteGroupBuilder MapOpsAgent(this RouteGroupBuilder ops)
    {
        RouteGroupBuilder group = ops.MapGroup("/agent");
        group.MapGet("/settings", GetSettingsAsync).WithName("getAgentSettings");
        group.MapPut("/settings", SetSettingsAsync).WithName("setAgentSettings");
        group.MapGet("/audit", ListAuditAsync).WithName("listAgentAudit");
        group.MapGet("/tokens", ListTokensAsync).WithName("listDealerTokens");
        group.MapGet("/replay-tasks", ListReplayTasks).WithName("listAgentReplayTasks");
        group.MapPost("/replay", StartReplay).WithName("startAgentReplay");
        return ops;
    }

    private static async Task<Ok<AgentSettingsResponse>> GetSettingsAsync(AppDbContext db, AgentOptions options, CancellationToken cancellationToken) =>
        TypedResults.Ok(await SettingsOf(db, options, cancellationToken));

    private static async Task<Results<Ok<AgentSettingsResponse>, ValidationProblem>> SetSettingsAsync(
        AgentSettingsUpdate update,
        AppDbContext db,
        AgentOptions options,
        CancellationToken cancellationToken)
    {
        if (update.ToolsEnabled is null && update.WebMcpEnabled is null)
        {
            return ProblemResults.Invalid("settings", "Send toolsEnabled, webMcpEnabled or both.");
        }

        StorefrontSettingsEntity settings = await db.Settings.SingleAsync(candidate => candidate.Id == StorefrontSettingsEntity.SingletonId, cancellationToken);
        settings.AgentToolsEnabled = update.ToolsEnabled ?? settings.AgentToolsEnabled;
        settings.EnableWebMcpTools = update.WebMcpEnabled ?? settings.EnableWebMcpTools;
        await db.SaveChangesAsync(cancellationToken);
        return TypedResults.Ok(await SettingsOf(db, options, cancellationToken));
    }

    private static async Task<AgentSettingsResponse> SettingsOf(AppDbContext db, AgentOptions options, CancellationToken cancellationToken)
    {
        StorefrontSettingsEntity settings = await db.Settings.AsNoTracking().SingleAsync(candidate => candidate.Id == StorefrontSettingsEntity.SingletonId, cancellationToken);
        int auditCount = await db.AgentAudit.CountAsync(cancellationToken);
        return new AgentSettingsResponse(
            settings.AgentToolsEnabled,
            settings.EnableWebMcpTools,
            new AgentCapsResponse(options.MaxLineQuantity, options.MaxCartLines, options.RateLimitPerMinute),
            auditCount);
    }

    private static async Task<Results<Ok<List<AgentAuditEntryResponse>>, ValidationProblem>> ListAuditAsync(
        string? outcome,
        string? tool,
        string? channel,
        string? customerId,
        int? limit,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        Dictionary<string, string[]> errors = [];
        if (outcome is not null && !AgentWire.TryParseOutcome(outcome, out _))
        {
            errors["outcome"] = ["outcome must be ok, denied, rejected, disabled, rateLimited or error."];
        }

        if (tool is not null && !AgentWire.TryParseTool(tool, out _))
        {
            errors["tool"] = ["tool must be one of the seven tool names."];
        }

        if (channel is not null && !AgentWire.TryParseChannel(channel, out _))
        {
            errors["channel"] = ["channel must be mcp, webmcp, replay or api."];
        }

        if (customerId is { Length: > MaxCustomerIdLength })
        {
            errors["customerId"] = [$"customerId has at most {MaxCustomerIdLength} characters."];
        }

        int size = limit ?? DefaultLimit;
        if (size is < 1 or > MaxLimit)
        {
            errors["limit"] = [$"limit must be from 1 to {MaxLimit}."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        IQueryable<AgentAuditEntity> query = db.AgentAudit.AsNoTracking();
        if (outcome is not null)
        {
            query = query.Where(row => row.Outcome == outcome);
        }

        if (tool is not null)
        {
            query = query.Where(row => row.Tool == tool);
        }

        if (channel is not null)
        {
            query = query.Where(row => row.Channel == channel);
        }

        if (customerId is not null)
        {
            query = query.Where(row => row.CustomerId == customerId);
        }

        List<AgentAuditEntity> rows = await query.OrderByDescending(row => row.Id).Take(size).ToListAsync(cancellationToken);
        return TypedResults.Ok(rows.Select(row => new AgentAuditEntryResponse(
            row.Id,
            row.At,
            row.Channel,
            row.Tool,
            row.Outcome,
            row.CustomerId,
            row.UserEmail,
            row.Reason,
            row.Arguments,
            row.DurationMs,
            row.TraceId,
            row.ReplayTaskId)).ToList());
    }

    private static async Task<Ok<List<DealerTokenResponse>>> ListTokensAsync(AppDbContext db, DealerTokens tokens, CancellationToken cancellationToken)
    {
        List<(string Id, string Name)> customers = [.. (await db.Customers.AsNoTracking().OrderBy(customer => customer.Id).Select(customer => new { customer.Id, customer.Name }).ToListAsync(cancellationToken))
            .Select(customer => (customer.Id, customer.Name))];
        return TypedResults.Ok(customers.Select(customer => new DealerTokenResponse(customer.Id, customer.Name, tokens.For(customer.Id))).ToList());
    }

    private static Ok<List<AgentReplayTaskResponse>> ListReplayTasks(EvalTaskCatalog catalog) =>
        TypedResults.Ok(catalog.Tasks.Select(task => new AgentReplayTaskResponse(
            task.Id,
            task.Title,
            task.Prompt,
            task.CustomerId,
            task.Transcript.Count,
            task.ExpectedCart.Lines.Count)).ToList());

    private static Results<Accepted<AgentReplayStartedResponse>, ValidationProblem, ProblemHttpResult> StartReplay(
        AgentReplayRequest request,
        EvalTaskCatalog catalog,
        AgentReplayRunner runner)
    {
        if (string.IsNullOrWhiteSpace(request.TaskId) || request.TaskId.Length > MaxTaskIdLength)
        {
            return ProblemResults.Invalid("taskId", $"taskId is required and has at most {MaxTaskIdLength} characters.");
        }

        EvalTask? task = catalog.Find(request.TaskId);
        if (task is null)
        {
            return ProblemResults.NotFound($"No replay task '{request.TaskId}'.");
        }

        if (!runner.TryStart(task))
        {
            return ProblemResults.Conflict("A replay is already running. Wait for it to finish, or reset the demo to cancel it.");
        }

        return TypedResults.Accepted("/api/v1/agent/status", new AgentReplayStartedResponse(task.Id, task.CustomerId, task.Transcript.Count));
    }
}
