using System.Text.Json;
using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Edi;
using DealerQuoteToOrder.Api.Http;
using DealerQuoteToOrder.Api.Security;
using DealerQuoteToOrder.Edi.Pipeline;
using DealerQuoteToOrder.Edi.Playground;
using DealerQuoteToOrder.Edi.X12;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DealerQuoteToOrder.Api.Endpoints;

/// <summary>Trading partner routes under <c>/api/v1/edi</c>: the partner list, the sample documents and the stateless playground. Ops role only.</summary>
public static class EdiEndpoints
{
    private const int MaxPartnerIdLength = 32;
    private const int MaxContentLength = 65536;

    /// <summary>Maps the routes.</summary>
    public static IEndpointRouteBuilder MapEdi(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapGroup("/api/v1/edi").RequireAuthorization(Policies.Ops);
        group.MapGet("/partners", ListPartners).WithName("listEdiPartners");
        group.MapGet("/fixtures", ListFixtures).WithName("listEdiFixtures");
        group.MapPost("/playground", RunPlayground).WithName("runEdiPlayground");
        return routes;
    }

    private static Ok<List<EdiPartnerResponse>> ListPartners(PartnerDirectory partners) =>
        TypedResults.Ok(partners.All().Select(partner => new EdiPartnerResponse(
            partner.Profile.Id,
            partner.Profile.Name,
            partner.Profile.CustomerId,
            partner.Profile.Version,
            partner.Profile.Interchange.PartnerQualifier,
            partner.Profile.Interchange.PartnerId,
            partner.Profile.PriceTolerancePercent,
            partner.Profile.PriceVarianceAction,
            partner.Profile.ShipNotice.Gs1CompanyPrefix)).ToList());

    private static Ok<List<EdiFixtureResponse>> ListFixtures(FixtureCatalog fixtures) =>
        TypedResults.Ok(fixtures.All().Select(fixture => new EdiFixtureResponse(fixture.Name, fixture.PartnerId, fixture.Scenario, fixture.Title, fixture.Content)).ToList());

    private static Results<ContentHttpResult, ValidationProblem, ProblemHttpResult> RunPlayground(
        EdiPlaygroundRequest? request,
        PartnerDirectory partners,
        TimeProvider clock)
    {
        Dictionary<string, string[]> errors = [];
        if (string.IsNullOrWhiteSpace(request?.PartnerId) || request.PartnerId.Length > MaxPartnerIdLength)
        {
            errors["partnerId"] = [$"partnerId is required and has at most {MaxPartnerIdLength} characters."];
        }

        if (string.IsNullOrEmpty(request?.Content) || request.Content.Length > MaxContentLength)
        {
            errors["content"] = [$"content is required and has at most {MaxContentLength} characters."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        PartnerRuntime? partner = partners.Find(request!.PartnerId!);
        if (partner is null)
        {
            return ProblemResults.NotFound($"No trading partner '{request.PartnerId}'.");
        }

        InboundResult result = EdiInboundPipeline.Run(
            request.Content!,
            partner.Profile,
            partner.Items,
            partner.Prices,
            partner.ShipToByLocationCode,
            partner.DefaultShipToId,
            ControlNumbers.First,
            clock.GetUtcNow());
        return TypedResults.Content(
            JsonSerializer.Serialize(result.ToPlaygroundResult(), EdiPlaygroundJsonContext.Default.EdiPlaygroundResult),
            "application/json");
    }
}
