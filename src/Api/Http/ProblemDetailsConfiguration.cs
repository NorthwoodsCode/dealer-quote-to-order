using System.Diagnostics;

namespace DealerQuoteToOrder.Api.Http;

/// <summary>Problem details carry the W3C trace id so the ops log and the UI can be correlated.</summary>
public static class ProblemDetailsConfiguration
{
    /// <summary>Extension member that holds the trace id.</summary>
    public const string TraceIdKey = "traceId";

    /// <summary>Adds <c>traceId</c> to every problem document.</summary>
    public static void Configure(ProblemDetailsOptions options) =>
        options.CustomizeProblemDetails = context =>
            context.ProblemDetails.Extensions[TraceIdKey] =
                Activity.Current?.TraceId.ToHexString() ?? context.HttpContext.TraceIdentifier;
}
