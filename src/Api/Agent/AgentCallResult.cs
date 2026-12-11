using System.Security.Claims;

namespace DealerQuoteToOrder.Api.Agent;

/// <summary>Who is calling a tool and through which channel.</summary>
/// <param name="Principal">The signed-in principal; its customer claim is the scope.</param>
/// <param name="Channel">Which client is calling.</param>
/// <param name="ReplayTaskId">The recorded task, for replay calls.</param>
public sealed record AgentCaller(ClaimsPrincipal Principal, AgentChannel Channel, string? ReplayTaskId = null);

/// <summary>The transport-free answer of one tool call: the audit outcome, the HTTP status and either a value or a problem.</summary>
public sealed record AgentCallResult
{
    private const string ProblemTypePrefix = "urn:northwoods-demo:problem:";

    /// <summary>Problem type of the kill switch answer; it ends in <c>agent-tools-disabled</c>.</summary>
    public const string DisabledType = ProblemTypePrefix + "agent-tools-disabled";

    /// <summary>Problem type of the rate limit answer.</summary>
    public const string RateLimitedType = ProblemTypePrefix + "agent-rate-limited";

    /// <summary>Problem type of an ERP that did not answer.</summary>
    public const string ErpUnavailableType = ProblemTypePrefix + "erp-unavailable";

    /// <summary>How the call ends in the audit log.</summary>
    public required AgentAuditOutcome Outcome { get; init; }

    /// <summary>The HTTP status the call maps to.</summary>
    public required int StatusCode { get; init; }

    /// <summary>The tool's value on success.</summary>
    public object? Value { get; init; }

    /// <summary>Problem title when the call did not succeed.</summary>
    public string? Title { get; init; }

    /// <summary>Problem detail when the call did not succeed.</summary>
    public string? Detail { get; init; }

    /// <summary>Problem type URI, when the problem has a specific one.</summary>
    public string? Type { get; init; }

    /// <summary>Validation errors by field, for a rejected call.</summary>
    public IReadOnlyDictionary<string, string[]>? Errors { get; init; }

    /// <summary>True for a successful call.</summary>
    public bool IsOk => Outcome == AgentAuditOutcome.Ok;

    /// <summary>The one line the audit log keeps as the reason: the detail, or the validation messages.</summary>
    public string? Reason => Errors is { Count: > 0 }
        ? string.Join(" ", Errors.Select(error => $"{error.Key}: {string.Join(" ", error.Value)}"))
        : Detail;

    /// <summary>A successful call.</summary>
    public static AgentCallResult Ok(object value) => new() { Outcome = AgentAuditOutcome.Ok, StatusCode = StatusCodes.Status200OK, Value = value };

    /// <summary>403: another customer's data, or no customer scope.</summary>
    public static AgentCallResult Denied(string detail) =>
        new() { Outcome = AgentAuditOutcome.Denied, StatusCode = StatusCodes.Status403Forbidden, Title = "Forbidden", Detail = detail };

    /// <summary>400 with the reasons by field.</summary>
    public static AgentCallResult Rejected(IReadOnlyDictionary<string, string[]> errors) =>
        new() { Outcome = AgentAuditOutcome.Rejected, StatusCode = StatusCodes.Status400BadRequest, Title = "One or more validation errors occurred.", Errors = errors };

    /// <summary>400 with one reason under one key.</summary>
    public static AgentCallResult Rejected(string key, string reason) =>
        Rejected(new Dictionary<string, string[]> { [key] = [reason] });

    /// <summary>404 for a resource that does not exist.</summary>
    public static AgentCallResult NotFound(string detail) =>
        new() { Outcome = AgentAuditOutcome.Rejected, StatusCode = StatusCodes.Status404NotFound, Title = "Not found", Detail = detail };

    /// <summary>503 because the operator's kill switch is off.</summary>
    public static AgentCallResult Disabled() => new()
    {
        Outcome = AgentAuditOutcome.Disabled,
        StatusCode = StatusCodes.Status503ServiceUnavailable,
        Title = "Agent tools are disabled",
        Detail = "The operator switched the agent tools off. Ask the operator to switch them on again.",
        Type = DisabledType,
    };

    /// <summary>429 with the limit and the time to retry.</summary>
    public static AgentCallResult RateLimited(int limitPerMinute, TimeSpan retryAfter) => new()
    {
        Outcome = AgentAuditOutcome.RateLimited,
        StatusCode = StatusCodes.Status429TooManyRequests,
        Title = "Too many requests",
        Detail = $"The limit is {limitPerMinute} tool calls per minute per caller. Retry in {Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds))} seconds.",
        Type = RateLimitedType,
    };

    /// <summary>503 because the ERP did not answer and no cached answer exists.</summary>
    public static AgentCallResult ErpUnavailable(string detail) => new()
    {
        Outcome = AgentAuditOutcome.Error,
        StatusCode = StatusCodes.Status503ServiceUnavailable,
        Title = "ERP unavailable",
        Detail = detail,
        Type = ErpUnavailableType,
    };

    /// <summary>Shapes the answer as an HTTP result: 200 with the value, or a problem with a trace id.</summary>
    public IResult ToHttpResult()
    {
        if (IsOk)
        {
            return TypedResults.Ok(Value);
        }

        if (Errors is not null)
        {
            return TypedResults.ValidationProblem(Errors.ToDictionary(error => error.Key, error => error.Value));
        }

        return TypedResults.Problem(title: Title, detail: Detail, statusCode: StatusCode, type: Type);
    }
}
