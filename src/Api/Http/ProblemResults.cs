using Microsoft.AspNetCore.Http.HttpResults;

namespace DealerQuoteToOrder.Api.Http;

/// <summary>Builders for the problem responses the routes share.</summary>
public static class ProblemResults
{
    /// <summary>404 for a resource that does not exist or is not visible to the caller.</summary>
    public static ProblemHttpResult NotFound(string detail) =>
        TypedResults.Problem(title: "Not found", detail: detail, statusCode: StatusCodes.Status404NotFound);

    /// <summary>403 for a signed-in user who may not do this.</summary>
    public static ProblemHttpResult Forbidden(string detail) =>
        TypedResults.Problem(title: "Forbidden", detail: detail, statusCode: StatusCodes.Status403Forbidden);

    /// <summary>409 for a request that conflicts with the current state of the resource.</summary>
    public static ProblemHttpResult Conflict(string detail) =>
        TypedResults.Problem(title: "Conflict", detail: detail, statusCode: StatusCodes.Status409Conflict);

    /// <summary>503 for an ERP that did not answer when no cached answer exists.</summary>
    public static ProblemHttpResult ErpUnavailable(string detail) =>
        TypedResults.Problem(title: "ERP unavailable", detail: detail, statusCode: StatusCodes.Status503ServiceUnavailable);

    /// <summary>400 with one error under one key.</summary>
    public static ValidationProblem Invalid(string key, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [key] = [message] });
}
