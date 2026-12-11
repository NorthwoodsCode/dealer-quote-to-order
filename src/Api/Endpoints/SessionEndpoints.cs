using System.Security.Claims;
using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Api.Security;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Endpoints;

/// <summary>Demo sign-in: <c>/api/v1/sessions</c> and <c>/api/v1/sessions/current</c>.</summary>
public static class SessionEndpoints
{
    private const int MaxEmailLength = 254;

    /// <summary>Maps the session routes.</summary>
    public static IEndpointRouteBuilder MapSessions(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapGroup("/api/v1/sessions");
        group.MapGet("/options", GetOptionsAsync).WithName("getSessionOptions").AllowAnonymous();
        group.MapPost("/", CreateAsync).WithName("createSession").AllowAnonymous();
        group.MapGet("/current", GetCurrentAsync).WithName("getCurrentSession").RequireAuthorization();
        group.MapDelete("/current", DeleteCurrentAsync).WithName("deleteCurrentSession").AllowAnonymous();
        return routes;
    }

    private static async Task<Ok<List<SessionOptionResponse>>> GetOptionsAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        List<SessionOptionResponse> options = await db.Users.AsNoTracking()
            .OrderBy(user => user.Role)
            .ThenBy(user => user.Email)
            .Select(user => new SessionOptionResponse(
                user.Email,
                user.DisplayName,
                user.Role,
                user.CustomerId,
                db.Customers.Where(customer => customer.Id == user.CustomerId).Select(customer => customer.Name).FirstOrDefault()))
            .ToListAsync(cancellationToken);
        return TypedResults.Ok(options);
    }

    private static async Task<Results<Created<SessionResponse>, ValidationProblem, ProblemHttpResult>> CreateAsync(
        CreateSessionRequest request,
        AppDbContext db,
        SessionStore sessions,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        string email = request.Email?.Trim() ?? string.Empty;
        if (email.Length == 0)
        {
            return ValidationFailure("Email is required.");
        }

        if (email.Length > MaxEmailLength || !email.Contains('@', StringComparison.Ordinal))
        {
            return ValidationFailure("Email must be a valid address.");
        }

        DemoUserEntity? user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Email == email, cancellationToken);
        if (user is null)
        {
            return TypedResults.Problem(
                title: "No seeded user has that email",
                detail: $"'{email}' is not one of the demo users. Use GET /api/v1/sessions/options to list them.",
                statusCode: StatusCodes.Status404NotFound);
        }

        DemoSession session = sessions.Create(user.Email);
        SessionCookie.Append(context.Response, session);
        return TypedResults.Created("/api/v1/sessions/current", await SessionPresenter.PresentAsync(db, user, cancellationToken));
    }

    private static async Task<Results<Ok<SessionResponse>, UnauthorizedHttpResult>> GetCurrentAsync(
        ClaimsPrincipal principal,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        string? email = DemoClaims.Email(principal);
        DemoUserEntity? user = email is null
            ? null
            : await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Email == email, cancellationToken);
        return user is null
            ? TypedResults.Unauthorized()
            : TypedResults.Ok(await SessionPresenter.PresentAsync(db, user, cancellationToken));
    }

    private static NoContent DeleteCurrentAsync(HttpContext context, SessionStore sessions)
    {
        if (context.Request.Cookies.TryGetValue(SessionCookie.Name, out string? sessionId) && !string.IsNullOrEmpty(sessionId))
        {
            sessions.Remove(sessionId);
        }

        SessionCookie.Clear(context.Response);
        return TypedResults.NoContent();
    }

    private static ValidationProblem ValidationFailure(string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["email"] = [message] });
}
