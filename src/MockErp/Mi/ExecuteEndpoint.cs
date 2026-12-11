using DealerQuoteToOrder.MockErp.Auth;
using DealerQuoteToOrder.MockErp.Chaos;

namespace DealerQuoteToOrder.MockErp.Mi;

/// <summary><c>GET /M3/m3api-rest/v2/execute/{program}/{transaction}</c>: dispatches to the registered <see cref="IMiProgram"/>.</summary>
public static class ExecuteEndpoint
{
    private const string DefaultCompany = "1";

    /// <summary>Maps the execute route behind the bearer filter.</summary>
    public static IEndpointRouteBuilder MapExecute(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/M3/m3api-rest/v2/execute/{program}/{transaction}", Execute)
            .RequireBearer()
            .WithName("execute");
        return routes;
    }

    private static IResult Execute(string program, string transaction, HttpRequest request, IEnumerable<IMiProgram> programs, ChaosState chaos)
    {
        IMiProgram? found = programs.FirstOrDefault(candidate => string.Equals(candidate.Name, program, StringComparison.Ordinal));
        if (found is null)
        {
            return Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Unknown program", detail: $"No program named '{program}'.");
        }

        MiTransaction? run = found.Find(transaction);
        if (run is null)
        {
            return Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Unknown transaction", detail: $"Program '{program}' has no transaction '{transaction}'.");
        }

        MiInput input = new(request.Query);
        MiResult result = run(input);
        if (result.IsSuccess)
        {
            string company = input.Get("CONO") ?? DefaultCompany;
            result = MiResult.Ok(result.Records.Select(record => WithCompany(record, company)));
        }

        if (result.IsSuccess && IsConfirm(program, transaction) && chaos.TryConsumeTimeoutAfterCommit())
        {
            return Results.Problem(
                statusCode: StatusCodes.Status504GatewayTimeout,
                title: "Gateway timeout",
                detail: "Gateway timeout: the response was lost after the order was created");
        }

        return TypedResults.Ok(ExecuteEnvelope.From(program, transaction, result));
    }

    private static bool IsConfirm(string program, string transaction) =>
        string.Equals(program, "OIS100MI", StringComparison.Ordinal) && string.Equals(transaction, "Confirm", StringComparison.Ordinal);

    private static Dictionary<string, string> WithCompany(IReadOnlyDictionary<string, string> record, string company)
    {
        Dictionary<string, string> copy = new(record, StringComparer.Ordinal);
        copy.TryAdd("CONO", company);
        return copy;
    }
}
