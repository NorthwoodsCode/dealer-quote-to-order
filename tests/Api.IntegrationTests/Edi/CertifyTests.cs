using DealerQuoteToOrder.Api.Edi;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Edi;

/// <summary>Runs every sample scenario for a partner the way <c>edi certify</c> does and compares the replies with the expected ones.</summary>
[Trait("DependsOn", "HandWritten")]
public sealed class CertifyTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("BIGBOX")]
    [InlineData("LAKEPART")]
    public async Task Every_scenario_of_a_partner_passes(string partnerId)
    {
        using HttpClient warm = await factory.SignedInOpsAsync();
        EdiCertifier certifier = factory.Services.GetRequiredService<EdiCertifier>();

        IReadOnlyList<CertificationRow> rows = await certifier.RunAsync(partnerId, Ct);

        rows.ShouldNotBeEmpty();
        rows.Where(row => !row.Passed).ShouldBeEmpty();
    }
}
