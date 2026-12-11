namespace DealerQuoteToOrder.MockErp.Auth;

/// <summary>Endpoint filter that requires a known, unexpired bearer token from <see cref="TokenIssuer"/>.</summary>
public static class BearerFilter
{
    private const string Scheme = "Bearer ";

    /// <summary>Protects the endpoint or group: a missing or unknown token answers 401 problem+json.</summary>
    public static TBuilder RequireBearer<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        builder.AddEndpointFilter(static async (context, next) =>
        {
            string header = context.HttpContext.Request.Headers.Authorization.ToString();
            TokenIssuer issuer = context.HttpContext.RequestServices.GetRequiredService<TokenIssuer>();
            if (header.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase)
                && issuer.TryValidate(header[Scheme.Length..].Trim(), out _))
            {
                return await next(context);
            }

            context.HttpContext.Response.Headers.WWWAuthenticate = "Bearer";
            return Results.Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Unauthorized",
                detail: "A valid bearer token from POST /oauth/token is required.");
        });
        return builder;
    }
}
