using System.Globalization;
using DealerQuoteToOrder.Edi.Certification;
using DealerQuoteToOrder.Edi.Envelope;
using DealerQuoteToOrder.Edi.Mapping;

namespace DealerQuoteToOrder.Api.Edi;

/// <summary>One line of the certification table.</summary>
/// <param name="Scenario">The scenario's contract name.</param>
/// <param name="Expected">What the partner's profile says must happen.</param>
/// <param name="Actual">What happened.</param>
/// <param name="Passed">True when they agree.</param>
public sealed record CertificationRow(string Scenario, string Expected, string Actual, bool Passed);

/// <summary>
/// Certifies a trading partner without a test per partner: builds the seven scenarios from its profile and item file, runs each through
/// <see cref="EdiInboundProcessor"/> in a scope of its own, and compares the outcome with the expectation the profile implies.
/// </summary>
public sealed class EdiCertifier(IServiceScopeFactory scopes, PartnerDirectory partners, TimeProvider clock)
{
    /// <summary>Runs every scenario in order against the current database and ERP.</summary>
    /// <exception cref="ArgumentException">There is no such partner.</exception>
    public async Task<IReadOnlyList<CertificationRow>> RunAsync(string partnerId, CancellationToken cancellationToken)
    {
        PartnerRuntime partner = partners.Find(partnerId) ?? throw new ArgumentException($"No partner '{partnerId}'.", nameof(partnerId));
        IReadOnlyList<CertificationCase> cases = CertificationScenarios.Build(partner.Profile, partner.Items, partner.Prices, clock.GetUtcNow());
        List<CertificationRow> rows = [];
        foreach (CertificationCase scenario in cases)
        {
            await using AsyncServiceScope scope = scopes.CreateAsyncScope();
            EdiProcessingResult result = await scope.ServiceProvider.GetRequiredService<IEdiInboundProcessor>()
                .ProcessAsync(partnerId, $"certify-{scenario.Scenario.ToWire()}.edi", scenario.Content, cancellationToken);
            rows.Add(Compare(scenario, result));
        }

        return rows;
    }

    private static CertificationRow Compare(CertificationCase scenario, EdiProcessingResult result)
    {
        ScenarioExpectation expected = scenario.Expected;
        string ack997 = result.Envelope?.Status.ToCode() ?? "-";
        string[] codes = [.. result.Envelope?.Sets.SelectMany(set => set.Codes) ?? []];
        string[] lineCodes = [.. result.Mapping?.Lines.Select(line => line.Status.ToAckCode()) ?? []];
        bool ack855Expected = expected.Ack855Type is not null;
        string[] actualLineCodes = result.Ack855Type is null ? [] : lineCodes;

        bool passed = ack997 == expected.Ack997Status
            && (expected.Ak502Code is null || codes.Contains(expected.Ak502Code))
            && result.Ack855Type == expected.Ack855Type
            && (!ack855Expected || actualLineCodes.SequenceEqual(expected.LineCodes))
            && result.Status == expected.DocumentStatus
            && result.OrderLineCount == expected.OrderLineCount;
        return new CertificationRow(
            scenario.Scenario.ToWire(),
            Describe(expected.Ack997Status, expected.Ak502Code, expected.Ack855Type, expected.LineCodes, expected.DocumentStatus, expected.OrderLineCount),
            Describe(ack997, codes.FirstOrDefault(), result.Ack855Type, actualLineCodes, result.Status, result.OrderLineCount),
            passed);
    }

    private static string Describe(string ack997, string? ak502, string? ack855, IReadOnlyList<string> lineCodes, string status, int orderLines)
    {
        string envelope = ak502 is null ? $"997 {ack997}" : $"997 {ack997} (AK502 {ak502})";
        string acknowledgment = ack855 is null ? "no 855" : $"855 {ack855} [{string.Join(' ', lineCodes)}]";
        return string.Create(CultureInfo.InvariantCulture, $"{envelope}, {acknowledgment}, {status}, {orderLines} order lines");
    }
}
