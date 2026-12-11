using DealerQuoteToOrder.Domain.Preview;
using DealerQuoteToOrder.Domain.Seed;
using DealerQuoteToOrder.Edi.Certification;
using DealerQuoteToOrder.Edi.Mapping;
using DealerQuoteToOrder.Edi.Partners;
using DealerQuoteToOrder.Edi.Pipeline;
using DealerQuoteToOrder.Edi.Tests.Support;
using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Tests.Certification;

public sealed class CertificationScenariosTests
{
    private static readonly EdiScenario[] AllScenarios = Enum.GetValues<EdiScenario>();

    private static string Describe(ScenarioExpectation expected) =>
        $"{expected.Ack997Status}/{expected.Ak502Code}/{expected.Ack855Type}/{string.Join(',', expected.LineCodes)}/{expected.DocumentStatus}/{expected.OrderLineCount}";

    private static IReadOnlyList<CertificationCase> Build(PartnerProfile profile) =>
        CertificationScenarios.Build(profile, TestPartner.Items, TestPartner.Prices, TestPartner.Clock);

    private static InboundResult RunWith(PartnerProfile profile, CertificationCase scenario, IContractPriceSource prices, ItemCrossReference items) =>
        EdiInboundPipeline.RunSegments(
            FixtureSegments.Split(scenario.Content),
            profile,
            items,
            prices,
            TestPartner.ShipTos,
            TestPartner.DefaultShipTo,
            ControlNumbers.First,
            TestPartner.Clock);

    private static void AssertMeets(CertificationCase scenario, InboundResult result, PartnerProfile profile)
    {
        ScenarioExpectation expected = scenario.Expected;
        AckFacts ack997 = new(result.Ack997!);
        ack997.Ak9Status.ShouldBe(expected.Ack997Status);
        if (expected.Ak502Code is not null)
        {
            ack997.Ak502Codes.ShouldContain(expected.Ak502Code);
        }

        if (expected.Ack855Type is null)
        {
            result.Ack855.ShouldBeNull();
        }
        else if (expected.DocumentStatus == "Duplicate")
        {
            result.Mapping.ShouldNotBeNull();
        }
        else
        {
            AckFacts ack855 = new(result.Ack855!);
            ack855.Bak02.ShouldBe(expected.Ack855Type);
            ack855.LineCodes.ShouldBe([.. expected.LineCodes]);
            result.Mapping!.OrderLines.Count().ShouldBe(expected.OrderLineCount);
        }

        if (expected.DocumentStatus == "Held")
        {
            result.Mapping!.Hold.ShouldBeTrue();
            profile.PriceVarianceAction.ShouldBe(VarianceActions.Hold);
        }
    }

    [Fact]
    public void Seven_scenarios_are_built_in_enum_order_with_the_contract_names()
    {
        IReadOnlyList<CertificationCase> cases = Build(TestPartner.Profile);

        cases.Select(scenario => scenario.Scenario).ShouldBe(AllScenarios);
        cases.Select(scenario => scenario.Scenario.ToWire()).ShouldBe(["clean", "unknown-item", "uom-mismatch", "price-variance", "duplicate-po", "malformed-envelope", "non-default-delimiters"]);
    }

    [Fact]
    public void The_default_delimiter_scenarios_declare_the_partner_as_sender_and_the_last_uses_pipes()
    {
        IReadOnlyList<CertificationCase> cases = Build(TestPartner.Profile);

        foreach (CertificationCase scenario in cases.Take(6))
        {
            scenario.Content.ShouldStartWith("ISA*00*          *00*          *ZZ*BIGBOXDEMO     *ZZ*NWDEMOSUPPLY   *261210*0930*U*00401*");
        }

        string last = cases[^1].Content;
        last.ShouldStartWith("ISA|00|");
        SegmentReader.ReadDelimiters(last).ShouldBe(new Delimiters('|', '^', '\''));
    }

    [Theory]
    [InlineData(VarianceActions.AcceptAtContract, 2.0)]
    [InlineData(VarianceActions.RejectLine, 1.0)]
    [InlineData(VarianceActions.Hold, 2.0)]
    public void Each_default_delimiter_scenario_meets_its_expectation_for_every_variance_action(string action, double tolerance)
    {
        PartnerProfile profile = TestPartner.WithAction(action, (decimal)tolerance);

        foreach (CertificationCase scenario in Build(profile).Where(candidate => candidate.Scenario != EdiScenario.NonDefaultDelimiters))
        {
            AssertMeets(scenario, RunWith(profile, scenario, TestPartner.Prices, TestPartner.Items), profile);
        }
    }

    [Fact]
    [Trait("DependsOn", "HandWritten")]
    public void The_non_default_delimiter_scenario_is_read_with_the_segment_reader_and_meets_the_clean_expectation()
    {
        CertificationCase scenario = Build(TestPartner.Profile).Single(candidate => candidate.Scenario == EdiScenario.NonDefaultDelimiters);

        InboundResult result = EdiInboundPipeline.Run(scenario.Content, TestPartner.Profile, TestPartner.Items, TestPartner.Prices, TestPartner.ShipTos, TestPartner.DefaultShipTo, ControlNumbers.First, TestPartner.Clock);

        AssertMeets(scenario, result, TestPartner.Profile);
    }

    [Fact]
    public void The_expectations_follow_the_profile_action()
    {
        ScenarioExpectation Price(string action) => Build(TestPartner.WithAction(action)).Single(candidate => candidate.Scenario == EdiScenario.PriceVariance).Expected;

        Describe(Price(VarianceActions.AcceptAtContract)).ShouldBe(Describe(new ScenarioExpectation("A", null, "AC", ["IP", "IA"], "Ordered", 2)));
        Describe(Price(VarianceActions.RejectLine)).ShouldBe(Describe(new ScenarioExpectation("A", null, "AC", ["IR", "IA"], "Ordered", 1)));
        Describe(Price(VarianceActions.Hold)).ShouldBe(Describe(new ScenarioExpectation("A", null, null, [], "Held", 0)));
    }

    [Fact]
    public void The_fixed_expectations_describe_the_other_six_scenarios()
    {
        IReadOnlyList<CertificationCase> cases = Build(TestPartner.Profile);

        Describe(cases[0].Expected).ShouldBe(Describe(new ScenarioExpectation("A", null, "AD", ["IA", "IA"], "Ordered", 2)));
        Describe(cases[1].Expected).ShouldBe(Describe(new ScenarioExpectation("A", null, "AC", ["IR", "IA"], "Ordered", 1)));
        Describe(cases[2].Expected).ShouldBe(Describe(new ScenarioExpectation("A", null, "AC", ["IA", "IQ", "IR"], "Ordered", 2)));
        Describe(cases[4].Expected).ShouldBe(Describe(new ScenarioExpectation("A", null, "RJ", ["IR", "IR"], "Duplicate", 0)));
        Describe(cases[5].Expected).ShouldBe(Describe(new ScenarioExpectation("R", "4", null, [], "Rejected", 0)));
        Describe(cases[6].Expected).ShouldBe(Describe(cases[0].Expected));
        cases[0].Expected.ExpectsOrder.ShouldBeTrue();
        cases[4].Expected.ExpectsOrder.ShouldBeFalse();
    }

    [Fact]
    public void The_duplicate_repeats_the_clean_PO_number_and_the_other_orders_have_their_own()
    {
        IReadOnlyList<CertificationCase> cases = Build(TestPartner.Profile);

        string[] poNumbers = [.. cases.Select(scenario => FixtureSegments.Split(scenario.Content.Replace('|', '*').Replace('^', '>').Replace('\'', '~')).Single(segment => segment.Id == "BEG").Element(3))];
        poNumbers[4].ShouldBe(poNumbers[0]);
        poNumbers.Distinct().Count().ShouldBe(6);
    }

    [Fact]
    public void A_second_partner_on_another_customer_certifies_with_no_code_change()
    {
        SeedSnapshot seed = SeedData.Load();
        PartnerProfile profile = TestPartner.Profile with
        {
            Id = "LAKEPART",
            CustomerId = "LAKESIDE",
            PriceVarianceAction = VarianceActions.RejectLine,
            PriceTolerancePercent = 1.0m,
        };
        ItemCrossReference items = ItemCrossReference.Parse("buyerPartNumber,productId,description\nLP-1,TRIMBD-1X4-PN,TRIM 1X4\nLP-2,CAULK-WHITE,CAULK\nLP-3,LAP-8-PINE,LAP 8\n");
        SeedContractPrices prices = new(seed, "LAKESIDE");

        IReadOnlyList<CertificationCase> cases = CertificationScenarios.Build(profile, items, prices, TestPartner.Clock);

        foreach (CertificationCase scenario in cases.Where(candidate => candidate.Scenario != EdiScenario.NonDefaultDelimiters))
        {
            AssertMeets(scenario, RunWith(profile, scenario, prices, items), profile);
        }
    }

    [Fact]
    public void The_unit_scenario_holds_a_clean_line_a_factor_converted_line_and_a_ZZ_line()
    {
        CertificationCase scenario = Build(TestPartner.Profile).Single(candidate => candidate.Scenario == EdiScenario.UomMismatch);

        string[] lines = [.. FixtureSegments.Split(scenario.Content).Where(segment => segment.Id == "PO1").Select(segment => string.Join('*', segment.Elements.Take(4)))];
        lines.Length.ShouldBe(3);
        lines[0].ShouldEndWith("*2*EA*8.29");
        lines[1].ShouldContain("*BX*");
        lines[2].ShouldContain("*ZZ*");
        scenario.Content.ShouldContain("CTT*3~");
        Describe(scenario.Expected).ShouldBe(Describe(new ScenarioExpectation("A", null, "AC", ["IA", "IQ", "IR"], "Ordered", 2)));
    }

    [Fact]
    public void A_profile_with_no_factor_mapping_gets_a_unit_scenario_of_a_clean_line_and_a_ZZ_line()
    {
        PartnerProfile profile = TestPartner.Profile with { UnitOfMeasureMap = new Dictionary<string, UnitMapping> { ["CA"] = new("CT", 1) } };

        CertificationCase scenario = Build(profile).Single(candidate => candidate.Scenario == EdiScenario.UomMismatch);

        Describe(scenario.Expected).ShouldBe(Describe(new ScenarioExpectation("A", null, "AC", ["IA", "IR"], "Ordered", 1)));
        scenario.Content.ShouldContain("CTT*2~");
        AssertMeets(scenario, RunWith(profile, scenario, TestPartner.Prices, TestPartner.Items), profile);
    }

    [Fact]
    public void A_factor_mapping_no_cross_referenced_item_can_use_leaves_the_clean_and_ZZ_lines()
    {
        PartnerProfile profile = TestPartner.Profile with { UnitOfMeasureMap = new Dictionary<string, UnitMapping> { ["BX"] = new("CT", 6) } };
        ItemCrossReference doors = ItemCrossReference.Parse("buyerPartNumber,productId,description\nA,DR-ST-36-80-6P,x\nB,DR-FG-36-80-HL,y\n");

        CertificationCase scenario = CertificationScenarios.Build(profile, doors, TestPartner.Prices, TestPartner.Clock).Single(candidate => candidate.Scenario == EdiScenario.UomMismatch);

        scenario.Expected.LineCodes.ShouldBe(["IA", "IR"]);
    }

    [Fact]
    public void A_cross_reference_without_two_quotable_items_cannot_be_certified()
    {
        ItemCrossReference tooSmall = ItemCrossReference.Parse("buyerPartNumber,productId,description\nA,TRIMBD-1X4-PN,x\n");

        Should.Throw<InvalidOperationException>(() => CertificationScenarios.Build(TestPartner.Profile, tooSmall, TestPartner.Prices, TestPartner.Clock));
    }

    [Theory]
    [InlineData("clean", true, EdiScenario.Clean)]
    [InlineData("price-variance", true, EdiScenario.PriceVariance)]
    [InlineData("non-default-delimiters", true, EdiScenario.NonDefaultDelimiters)]
    [InlineData("other", false, EdiScenario.Clean)]
    [InlineData(null, false, EdiScenario.Clean)]
    public void Scenario_names_round_trip_with_the_contract_spelling(string? wire, bool known, EdiScenario expected)
    {
        EdiScenarioNames.TryParse(wire, out EdiScenario scenario).ShouldBe(known);
        scenario.ShouldBe(expected);
    }
}
