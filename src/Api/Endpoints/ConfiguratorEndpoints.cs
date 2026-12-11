using System.Security.Claims;
using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Http;
using DealerQuoteToOrder.Api.Pricing;
using DealerQuoteToOrder.Api.Security;
using DealerQuoteToOrder.Domain.Configurator;
using DealerQuoteToOrder.Domain.Pricing;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DealerQuoteToOrder.Api.Endpoints;

/// <summary>Configurator routes under <c>/api/v1/configurator/{model}</c>; both are open to anonymous callers.</summary>
public static class ConfiguratorEndpoints
{
    private const int MaxQuantity = 9999;

    /// <summary>Maps the schema and validate routes.</summary>
    public static IEndpointRouteBuilder MapConfigurator(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapGroup("/api/v1/configurator/{model}").AllowAnonymous();
        group.MapGet("/schema", GetSchema).WithName("getConfiguratorSchema");
        group.MapPost("/validate", ValidateAsync).WithName("validateConfiguration");
        return routes;
    }

    private static Results<Ok<ConfiguratorSchemaResponse>, ProblemHttpResult> GetSchema(string model) =>
        ConfigurableModels.TryGet(model, out IConfigurableModel? found)
            ? TypedResults.Ok(ConfiguratorSchemaResponse.From(found.Schema))
            : ProblemResults.NotFound($"No configurable model '{model}'.");

    private static async Task<Results<Ok<ConfigurationResultResponse>, ValidationProblem, ProblemHttpResult>> ValidateAsync(
        string model,
        ConfigurationRequest request,
        ClaimsPrincipal principal,
        PriceService prices,
        CancellationToken cancellationToken)
    {
        if (!ConfigurableModels.TryGet(model, out IConfigurableModel? found))
        {
            return ProblemResults.NotFound($"No configurable model '{model}'.");
        }

        if (request.Selections is null)
        {
            return ProblemResults.Invalid("selections", "selections is required.");
        }

        int qty = request.Qty ?? 1;
        if (qty is < 1 or > MaxQuantity)
        {
            return ProblemResults.Invalid("qty", $"qty must be from 1 to {MaxQuantity}.");
        }

        ConfigurationResult result = found.Validate(request.Selections);
        ConfiguredPriceResponse? price = null;
        if (principal.Identity?.IsAuthenticated == true && CustomerScope.TryGet(principal, out string customerId))
        {
            PriceOutcome? basePrice = await prices.TryGetAsync(customerId, null, found.Schema.BaseProductId, "EA", qty, cancellationToken);
            if (basePrice is not null)
            {
                ConfiguredPrice composed = ConfiguredPricing.Compose(result, basePrice.ListPrice, basePrice.UnitPrice);
                price = new ConfiguredPriceResponse(
                    composed.Base,
                    [.. composed.Adders.Select(adder => new PriceAdderResponse(adder.RuleId, adder.Label, adder.Amount))],
                    composed.ContractAdjustment,
                    composed.Total,
                    basePrice.Currency,
                    basePrice.Source,
                    basePrice.AsOf);
            }
        }

        return TypedResults.Ok(new ConfigurationResultResponse(
            result.Model,
            result.Valid,
            [.. result.Violations.Select(violation => new ViolationResponse(violation.RuleId, violation.Message, violation.OptionIds))],
            result.Derived,
            [.. result.Bom.Select(line => new BomLineResponse(line.Sku, line.Description, line.Qty))],
            price,
            result.LeadTimeDays));
    }
}
