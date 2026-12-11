using System.Text.Json;
using DealerQuoteToOrder.Domain.Customers;
using DealerQuoteToOrder.Domain.Seed;
using DealerQuoteToOrder.Edi.Partners;
using DealerQuoteToOrder.Edi.Pipeline;
using DealerQuoteToOrder.Edi.Playground;
using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Domain.Preview;

/// <summary>
/// The EDI functions the browser-only preview runs through WebAssembly: parse an interchange, and run the inbound pipeline to its
/// acknowledgments. The same C# produces the Api's playground result. Each takes JSON and returns JSON; a bad request returns the
/// <see cref="PreviewError"/> shape the other preview functions use.
/// </summary>
public static class PreviewEdi
{
    private const int MaxContentLength = 65536;
    private const int MaxPartnerIdLength = 32;

    private static readonly Lazy<SeedSnapshot> Seed = new(SeedData.Load);

    /// <summary>Reads an interchange without a partner profile.</summary>
    /// <param name="json">An <see cref="EdiParseRequest"/> as JSON: <c>{ "content": string }</c>.</param>
    /// <returns>An <see cref="EdiParseResult"/> as JSON, or a <see cref="PreviewError"/>.</returns>
    public static string ParseInterchange(string json)
    {
        if (!PreviewFunctions.TryRead(json, EdiPlaygroundJsonContext.Default.EdiParseRequest, out EdiParseRequest? request, out string error))
        {
            return error;
        }

        if (ContentProblem(request.Content) is { } problem)
        {
            return problem;
        }

        InboundResult result = EdiInboundPipeline.Inspect(request.Content!);
        return JsonSerializer.Serialize(PlaygroundConverter.ConvertParse(result), EdiPlaygroundJsonContext.Default.EdiParseResult);
    }

    /// <summary>Runs the inbound pipeline for a partner and returns the playground result.</summary>
    /// <param name="json">An <see cref="EdiAcknowledgeRequest"/> as JSON: partner id, content, the profile JSON as a string, the item CSV text and an ISO-8601 <c>asOf</c>.</param>
    /// <returns>An <see cref="EdiPlaygroundResult"/> as JSON, or a <see cref="PreviewError"/>.</returns>
    public static string BuildAcknowledgments(string json)
    {
        if (!PreviewFunctions.TryRead(json, EdiPlaygroundJsonContext.Default.EdiAcknowledgeRequest, out EdiAcknowledgeRequest? request, out string error))
        {
            return error;
        }

        if (string.IsNullOrWhiteSpace(request.PartnerId) || request.PartnerId.Length > MaxPartnerIdLength)
        {
            return PreviewFunctions.Fail(400, "partnerId", $"partnerId is required and at most {MaxPartnerIdLength} characters.");
        }

        if (ContentProblem(request.Content) is { } problem)
        {
            return problem;
        }

        PartnerProfile profile;
        ItemCrossReference items;
        try
        {
            profile = PartnerProfile.Parse(request.Profile ?? string.Empty);
        }
        catch (PartnerConfigurationException exception)
        {
            return PreviewFunctions.Fail(400, "profile", exception.Message);
        }

        try
        {
            items = ItemCrossReference.Parse(request.Items ?? string.Empty);
        }
        catch (PartnerConfigurationException exception)
        {
            return PreviewFunctions.Fail(400, "items", exception.Message);
        }

        if (profile.Id != request.PartnerId)
        {
            return PreviewFunctions.Fail(400, "partnerId", $"partnerId '{request.PartnerId}' does not match the profile id '{profile.Id}'.");
        }

        SeedSnapshot seed = Seed.Value;
        Customer? customer = seed.Customers.FirstOrDefault(candidate => candidate.Id == profile.CustomerId);
        if (customer is null)
        {
            return PreviewFunctions.Fail(400, "profile", $"The profile's customer '{profile.CustomerId}' is not in the seed.");
        }

        Dictionary<string, string> shipTos = customer.ShipTos
            .Where(shipTo => shipTo.PartnerLocationCode is not null)
            .ToDictionary(shipTo => shipTo.PartnerLocationCode!, shipTo => shipTo.Id, StringComparer.Ordinal);
        InboundResult result = EdiInboundPipeline.Run(
            request.Content!,
            profile,
            items,
            new SeedContractPrices(seed, customer.Id),
            shipTos,
            customer.DefaultShipTo.Id,
            ControlNumbers.First,
            (request.AsOf ?? DateTimeOffset.UtcNow).ToUniversalTime());
        return JsonSerializer.Serialize(result.ToPlaygroundResult(), EdiPlaygroundJsonContext.Default.EdiPlaygroundResult);
    }

    private static string? ContentProblem(string? content) =>
        string.IsNullOrEmpty(content) || content.Length > MaxContentLength
            ? PreviewFunctions.Fail(400, "content", $"content is required and at most {MaxContentLength} characters.")
            : null;
}
