using System.Globalization;
using DealerQuoteToOrder.Edi.Mapping;
using DealerQuoteToOrder.Edi.Partners;
using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Certification;

/// <summary>
/// Builds the seven certification 850s for a partner from its profile and cross-reference alone, with the expectation of each, so a
/// new partner is certified without writing a test. Documents are addressed from the partner to us, carry no ship-to (the default is
/// used) and are numbered by scenario so their interchange control numbers differ. The duplicate scenario repeats the clean PO
/// number, so it must run after the clean one against the same history.
/// </summary>
public static class CertificationScenarios
{
    private const string BaseUnit = "EA";
    private const int Quantity = 2;
    private const decimal ExtraVariancePercent = 5m;
    private static readonly Delimiters Alternate = new('|', '^', '\'');

    /// <summary>Builds the scenarios, in <see cref="EdiScenario"/> order.</summary>
    /// <param name="profile">The partner profile.</param>
    /// <param name="items">The partner's cross-reference.</param>
    /// <param name="prices">Contract prices for the partner's customer.</param>
    /// <param name="now">The moment stamped on every document.</param>
    /// <exception cref="InvalidOperationException">The cross-reference holds fewer than two items the price source can quote in <c>EA</c>.</exception>
    public static IReadOnlyList<CertificationCase> Build(PartnerProfile profile, ItemCrossReference items, IContractPriceSource prices, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(prices);

        List<Quoted> quoted = [.. items.Entries
            .Select(entry => (Entry: entry, Quote: prices.Quote(entry.ProductId, BaseUnit, Quantity)))
            .Where(pair => pair.Quote is not null && pair.Quote.Units.Any(unit => unit.Uom == BaseUnit && unit.Factor == 1))
            .Select(pair => new Quoted(pair.Entry, pair.Quote!))];
        if (quoted.Count < 2)
        {
            throw new InvalidOperationException("Certification needs two items the price source can quote in EA.");
        }

        Quoted first = quoted[0];
        Quoted second = quoted[1];
        Line? converted = ConvertedLine(profile, items, prices, first.Entry.ProductId);
        InterchangeBuilder builder = InterchangeBuilder.FromPartner(profile, Delimiters.Default);

        Line Good(Quoted item) => new(item.Entry, Quantity, BaseUnit, item.Quote.UnitPrice);
        Line Unknown() => new(new ItemCrossReferenceEntry("UNKNOWN-0001", string.Empty, "ITEM NOT IN THE CROSS-REFERENCE"), Quantity, BaseUnit, 9.99m);
        Line Ghost() => new(first.Entry, Quantity, "ZZ", first.Quote.UnitPrice);
        decimal beyond = Math.Round(first.Quote.UnitPrice * (1m + profile.PriceTolerancePercent / 100m + ExtraVariancePercent / 100m), 2, MidpointRounding.AwayFromZero);

        string Document(int index, string poNumber, Delimiters? delimiters, params Line[] lines) =>
            Write(delimiters is null ? builder : InterchangeBuilder.FromPartner(profile, delimiters), poNumber, new ControlNumbers(index, index, 1), now, lines);

        string clean = Document(1, "CERT-0001", null, Good(first), Good(second));
        string malformed = Document(6, "CERT-0006", null, Good(first), Good(second));
        // ST, BEG, two PO1 and PID pairs, CTT, SE.
        int setSegments = 8;

        Line[] unitLines = converted is null ? [Good(first), Ghost()] : [Good(first), converted, Ghost()];
        ScenarioExpectation unitExpectation = converted is null
            ? new ScenarioExpectation("A", null, "AC", ["IA", "IR"], "Ordered", 1)
            : new ScenarioExpectation("A", null, "AC", ["IA", "IQ", "IR"], "Ordered", 2);
        ScenarioExpectation ordered = new("A", null, "AD", ["IA", "IA"], "Ordered", 2);
        return
        [
            new CertificationCase(EdiScenario.Clean, clean, ordered),
            new CertificationCase(
                EdiScenario.UnknownItem,
                Document(2, "CERT-0002", null, Unknown(), Good(second)),
                new ScenarioExpectation("A", null, "AC", ["IR", "IA"], "Ordered", 1)),
            new CertificationCase(
                EdiScenario.UomMismatch,
                Document(3, "CERT-0003", null, unitLines),
                unitExpectation),
            new CertificationCase(
                EdiScenario.PriceVariance,
                Write(builder, "CERT-0004", new ControlNumbers(4, 4, 1), now, [new Line(first.Entry, Quantity, BaseUnit, beyond), Good(second)]),
                PriceVarianceExpectation(profile)),
            new CertificationCase(
                EdiScenario.DuplicatePo,
                Document(5, "CERT-0001", null, Good(first), Good(second)),
                new ScenarioExpectation("A", null, "RJ", ["IR", "IR"], "Duplicate", 0)),
            new CertificationCase(
                EdiScenario.MalformedEnvelope,
                malformed.Replace($"\nSE*{setSegments}*", $"\nSE*{setSegments + 1}*", StringComparison.Ordinal),
                new ScenarioExpectation("R", "4", null, [], "Rejected", 0)),
            new CertificationCase(
                EdiScenario.NonDefaultDelimiters,
                Document(7, "CERT-0007", Alternate, Good(first), Good(second)),
                ordered),
        ];
    }

    private static ScenarioExpectation PriceVarianceExpectation(PartnerProfile profile) => profile.PriceVarianceAction switch
    {
        VarianceActions.AcceptAtContract => new ScenarioExpectation("A", null, "AC", ["IP", "IA"], "Ordered", 2),
        VarianceActions.RejectLine => new ScenarioExpectation("A", null, "AC", ["IR", "IA"], "Ordered", 1),
        _ => new ScenarioExpectation("A", null, null, [], "Held", 0),
    };

    private static Line? ConvertedLine(PartnerProfile profile, ItemCrossReference items, IContractPriceSource prices, string cleanProductId)
    {
        foreach (UnitMapping mapping in profile.UnitOfMeasureMap.Values.Where(candidate => candidate.Factor > 1))
        {
            foreach (ItemCrossReferenceEntry entry in items.Entries.Where(candidate => candidate.ProductId != cleanProductId))
            {
                ContractQuote? quote = prices.Quote(entry.ProductId, mapping.Uom, Quantity * mapping.Factor);
                if (quote is { UnitPrice: > 0m } && quote.Units.Any(unit => unit.Uom == mapping.Uom))
                {
                    string partnerUnit = profile.UnitOfMeasureMap.First(pair => pair.Value == mapping).Key;
                    return new Line(entry, Quantity, partnerUnit, quote.UnitPrice * mapping.Factor);
                }
            }
        }

        return null;
    }

    private static string Write(InterchangeBuilder builder, string poNumber, ControlNumbers numbers, DateTimeOffset now, Line[] lines)
    {
        List<SegmentSpec> body = [new("BEG", "00", "NE", poNumber, string.Empty, now.UtcDateTime.ToString("yyyyMMdd", CultureInfo.InvariantCulture))];
        for (int index = 0; index < lines.Length; index++)
        {
            Line line = lines[index];
            body.Add(new SegmentSpec(
                "PO1",
                (index + 1).ToString(CultureInfo.InvariantCulture),
                line.Qty.ToString(CultureInfo.InvariantCulture),
                line.Uom,
                line.Price.ToString("0.00##", CultureInfo.InvariantCulture),
                string.Empty,
                "BP",
                line.Entry.BuyerPartNumber));
            body.Add(new SegmentSpec("PID", "F", string.Empty, string.Empty, string.Empty, line.Entry.Description));
        }

        body.Add(new SegmentSpec("CTT", lines.Length.ToString(CultureInfo.InvariantCulture)));
        return builder.Build("PO", "850", body, numbers, now);
    }

    private sealed record Quoted(ItemCrossReferenceEntry Entry, ContractQuote Quote);

    private sealed record Line(ItemCrossReferenceEntry Entry, int Qty, string Uom, decimal Price);
}
