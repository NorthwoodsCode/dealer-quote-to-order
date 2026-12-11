using System.Text.Json;
using DealerQuoteToOrder.Edi.Certification;
using DealerQuoteToOrder.Edi.Pipeline;
using DealerQuoteToOrder.Edi.Tests.Support;
using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Tests.Pipeline;

/// <summary>
/// Every committed fixture runs through the pipeline and its 997 and 855 are compared, byte for byte, with the golden files under
/// <c>edi/fixtures/expected</c> (fixed clock 2026-12-10T09:30:00Z, control numbers 1/1/1, BIGBOX). The plain tests read the text with
/// <see cref="FixtureSegments"/> and pass today; the tagged twins read it with <see cref="SegmentReader"/> and pass once the hand-written
/// <c>Split</c> exists.
/// </summary>
public sealed class FixtureGoldenTests
{
    public static TheoryData<string> DefaultDelimiterFixtures => ["clean", "unknown-item", "uom-mismatch", "price-variance", "duplicate-po", "malformed-envelope"];

    public static TheoryData<string> AllFixtures => [.. DefaultDelimiterFixtures, "non-default-delimiters"];

    private static void AssertGolden(string name, InboundResult result)
    {
        result.Ack997.ShouldBe(TestPartner.Golden($"{name}.997.edi"));
        string golden855 = TestPartner.FixtureFile(Path.Combine("expected", $"{name}.855.edi"));
        if (File.Exists(golden855))
        {
            result.Ack855.ShouldBe(File.ReadAllText(golden855));
        }
        else
        {
            result.Ack855.ShouldBeNull();
        }
    }

    [Theory]
    [MemberData(nameof(DefaultDelimiterFixtures))]
    public void The_acknowledgments_match_the_goldens_with_the_test_splitter(string name)
    {
        InboundResult result = EdiInboundPipeline.RunSegments(
            FixtureSegments.Split(TestPartner.Fixture(name)),
            TestPartner.Profile,
            TestPartner.Items,
            TestPartner.Prices,
            TestPartner.ShipTos,
            TestPartner.DefaultShipTo,
            ControlNumbers.First,
            TestPartner.Clock);

        AssertGolden(name, result);
    }

    [Theory]
    [MemberData(nameof(AllFixtures))]
    [Trait("DependsOn", "HandWritten")]
    public void The_acknowledgments_match_the_goldens_with_the_segment_reader(string name)
    {
        InboundResult result = EdiInboundPipeline.Run(
            TestPartner.Fixture(name),
            TestPartner.Profile,
            TestPartner.Items,
            TestPartner.Prices,
            TestPartner.ShipTos,
            TestPartner.DefaultShipTo,
            ControlNumbers.First,
            TestPartner.Clock);

        AssertGolden(name, result);
    }

    [Fact]
    public void The_manifest_lists_the_seven_fixtures_with_files_goldens_and_contract_scenario_names()
    {
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(TestPartner.FixtureFile("fixtures.json")));

        List<JsonElement> entries = [.. manifest.RootElement.EnumerateArray()];
        entries.Select(entry => entry.GetProperty("name").GetString()).ShouldBe(["clean", "unknown-item", "uom-mismatch", "price-variance", "duplicate-po", "malformed-envelope", "non-default-delimiters"]);
        foreach (JsonElement entry in entries)
        {
            string name = entry.GetProperty("name").GetString()!;
            entry.EnumerateObject().Select(property => property.Name).ShouldBe(["name", "partnerId", "scenario", "title", "file"]);
            entry.GetProperty("partnerId").GetString().ShouldBe("BIGBOX");
            entry.GetProperty("title").GetString().ShouldNotBeNullOrWhiteSpace();
            File.Exists(TestPartner.FixtureFile(entry.GetProperty("file").GetString()!)).ShouldBeTrue();
            EdiScenarioNames.TryParse(entry.GetProperty("scenario").GetString(), out EdiScenario scenario).ShouldBeTrue();
            scenario.ToWire().ShouldBe(name);
            File.Exists(TestPartner.FixtureFile(Path.Combine("expected", $"{name}.997.edi"))).ShouldBeTrue();
        }
    }

    [Fact]
    public void The_non_default_delimiter_fixture_really_uses_other_separators()
    {
        string text = TestPartner.Fixture("non-default-delimiters");

        SegmentReader.ReadDelimiters(text).ShouldBe(new Delimiters('|', '^', '\''));
        text.ShouldNotContain('~');
        text.ShouldNotContain('*');
    }

    [Fact]
    public void The_duplicate_fixture_repeats_the_clean_PO_number_under_another_ISA13()
    {
        string clean = TestPartner.Fixture("clean");
        string duplicate = TestPartner.Fixture("duplicate-po");

        duplicate.ShouldContain("BEG*00*NE*4500012345**");
        duplicate.ShouldContain("*000000105*");
        clean.ShouldContain("*000000101*");
    }
}
