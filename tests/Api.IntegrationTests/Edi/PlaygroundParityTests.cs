using System.Text.RegularExpressions;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Edi;

/// <summary>The playground replies match the golden files for every sample once the run-dependent values are masked.</summary>
[Trait("DependsOn", "HandWritten")]
public sealed partial class PlaygroundParityTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("clean")]
    [InlineData("unknown-item")]
    [InlineData("uom-mismatch")]
    [InlineData("price-variance")]
    [InlineData("duplicate-po")]
    [InlineData("malformed-envelope")]
    [InlineData("non-default-delimiters")]
    public async Task The_997_and_855_match_the_golden_files(string name)
    {
        using HttpClient ops = await factory.SignedInOpsAsync();
        EdiFixtureDocument fixture = (await ops.GetFixturesAsync()).Single(candidate => candidate.Name == name);

        EdiPlaygroundDocument result = await ops.PlaygroundAsync(fixture.PartnerId, fixture.Content);

        Mask(result.Ack997.ShouldNotBeNull()).ShouldBe(Mask(await Golden(name, "997")));
        if (name != "malformed-envelope")
        {
            Mask(result.Ack855.ShouldNotBeNull()).ShouldBe(Mask(await Golden(name, "855")));
        }
    }

    private async Task<string> Golden(string name, string type) =>
        await File.ReadAllTextAsync(Path.Combine(factory.EdiRoot, "fixtures", "expected", $"{name}.{type}.edi"), TestContext.Current.CancellationToken);

    private static string Mask(string text)
    {
        string flat = text.ReplaceLineEndings(string.Empty);
        flat = IsaDateTime().Replace(flat, "ISA*$1*$2*$3*$4*$5*$6*$7*$8*YYMMDD*HHMM*");
        flat = GsDateTime().Replace(flat, "GS*$1*$2*$3*DATE*TIME*");
        flat = Bak().Replace(flat, "BAK*$1*$2*$3*DATE");
        flat = ControlNumbers().Replace(flat, "$1N$2");
        return flat;
    }

    [GeneratedRegex(@"ISA\*([^*]*)\*([^*]*)\*([^*]*)\*([^*]*)\*([^*]*)\*([^*]*)\*([^*]*)\*([^*]*)\*\d{6}\*\d{4}\*")]
    private static partial Regex IsaDateTime();

    [GeneratedRegex(@"GS\*([^*]*)\*([^*]*)\*([^*]*)\*\d{8}\*\d{4,6}\*")]
    private static partial Regex GsDateTime();

    [GeneratedRegex(@"(?<=~|^)((?:ISA(?:\*[^*]*){12}|GS(?:\*[^*]*){5}|ST\*\d+|SE\*\d+|GE\*\d+|IEA\*\d+)\*)\d+(\*|~)")]
    private static partial Regex ControlNumbers();

    [GeneratedRegex(@"BAK\*([^*]*)\*([^*]*)\*([^*]*)\*\d{8}")]
    private static partial Regex Bak();
}
