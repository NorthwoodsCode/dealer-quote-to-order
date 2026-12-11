namespace DealerQuoteToOrder.Edi.Certification;

/// <summary>One certification scenario ready to run: the 850 text and what it must produce.</summary>
/// <param name="Scenario">Which scenario.</param>
/// <param name="Content">The 850 interchange text.</param>
/// <param name="Expected">The expected outcome.</param>
public sealed record CertificationCase(EdiScenario Scenario, string Content, ScenarioExpectation Expected);
