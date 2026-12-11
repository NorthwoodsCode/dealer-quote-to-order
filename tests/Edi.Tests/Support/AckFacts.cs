using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Tests.Support;

/// <summary>Reads the facts the certification and pipeline tests assert out of acknowledgment text (default delimiters, via <see cref="FixtureSegments"/>).</summary>
internal sealed class AckFacts(string text)
{
    private readonly IReadOnlyList<Segment> segments = FixtureSegments.Split(text);

    public string Ak9Status => segments.Single(segment => segment.Id == "AK9").Element(1);

    public string[] Ak502Codes => [.. segments.Where(segment => segment.Id == "AK5").SelectMany(segment => segment.Elements.Skip(1))];

    public string Bak02 => segments.Single(segment => segment.Id == "BAK").Element(2);

    public string[] LineCodes => [.. segments.Where(segment => segment.Id == "ACK").Select(segment => segment.Element(1))];
}
