using DealerQuoteToOrder.Api.Security;

namespace DealerQuoteToOrder.Api.Http;

/// <summary>
/// Keeps a dealer token on the agent tool routes. The token is a credential an MCP client holds on a model's behalf, so it may read and
/// prepare a cart under <c>/api/v1/agent</c> and nothing else: not the storefront cart, not <c>POST /api/v1/orders</c>, not the ops routes.
/// </summary>
public sealed class DealerTokenScopeMiddleware(RequestDelegate next, IProblemDetailsService problemDetails)
{
    /// <summary>The one route prefix a dealer token may call.</summary>
    public const string AgentRoot = "/api/v1/agent";

    /// <summary>Answers 403 when an agent-scoped principal calls a route outside <see cref="AgentRoot"/>; otherwise continues the pipeline.</summary>
    public async Task InvokeAsync(HttpContext context)
    {
        if (DemoClaims.IsAgentScoped(context.User) && !context.Request.Path.StartsWithSegments(AgentRoot))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await problemDetails.WriteAsync(new ProblemDetailsContext
            {
                HttpContext = context,
                ProblemDetails = new()
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "Forbidden",
                    Detail = $"A dealer token may call only the agent tool routes under {AgentRoot}. A person reviews and submits the cart in the storefront.",
                },
            });
            return;
        }

        await next(context);
    }
}
