using DealerQuoteToOrder.Api.Erp;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Erp;

public sealed class ErpRetryTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task With_the_ERP_down_a_read_is_attempted_three_times_and_each_write_once()
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        IErpClient erp = scope.ServiceProvider.GetRequiredService<IErpClient>();
        await erp.GetAvailabilityAsync("LAP-8-PINE", Ct);
        factory.ErpRequests.Clear();

        factory.ErpDown = true;
        try
        {
            await Should.ThrowAsync<ErpUnavailableException>(() => erp.GetAvailabilityAsync("LAP-8-PINE", Ct));
            string[] afterRead = [.. factory.ErpRequests];
            await Should.ThrowAsync<ErpUnavailableException>(() => erp.AddBatchHeadAsync(new ErpBatchHead("HOMETOWN", "~1", "PO-1", null, "HOME-1", "MAIN", "USD"), Ct));
            await Should.ThrowAsync<ErpUnavailableException>(() => erp.AddBatchLineAsync("1", new ErpBatchLine("LAP-8-PINE", 1, "EA", 1m, "Lap", "~1/1"), Ct));
            await Should.ThrowAsync<ErpUnavailableException>(() => erp.ConfirmAsync("1", Ct));
            string[] all = [.. factory.ErpRequests];

            afterRead.Count(path => path.Contains("/MockInventoryMI/", StringComparison.Ordinal)).ShouldBe(3);
            all.Count(path => path.Contains("/OIS100MI/AddBatchHead", StringComparison.Ordinal)).ShouldBe(1);
            all.Count(path => path.Contains("/OIS100MI/AddBatchLine", StringComparison.Ordinal)).ShouldBe(1);
            all.Count(path => path.Contains("/OIS100MI/Confirm", StringComparison.Ordinal)).ShouldBe(1);
        }
        finally
        {
            factory.ErpDown = false;
        }
    }
}
