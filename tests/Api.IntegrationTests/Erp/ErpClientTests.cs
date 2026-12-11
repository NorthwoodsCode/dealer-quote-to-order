using DealerQuoteToOrder.Api.Erp;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using DealerQuoteToOrder.Api.IntegrationTests.MockErp;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Erp;

public sealed class ErpClientTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private IErpClient Client()
    {
        factory.ErpDown = false;
        factory.RejectNextErpCalls = 0;
        return factory.Services.GetRequiredService<IErpClient>();
    }

    [Fact]
    public async Task Prices_come_from_the_ERP_per_customer()
    {
        IErpClient erp = Client();

        ErpPrice hometown = await erp.GetPriceAsync("HOMETOWN", "ENTRY-DOOR-SYS", "EA", 2, Ct);
        ErpPrice lakeside = await erp.GetPriceAsync("LAKESIDE", "ENTRY-DOOR-SYS", "EA", 2, Ct);

        hometown.UnitPrice.ShouldBe(634.00m);
        hometown.ExtendedPrice.ShouldBe(1268.00m);
        hometown.ListPrice.ShouldBe(689.00m);
        hometown.Currency.ShouldBe("USD");
        lakeside.UnitPrice.ShouldBe(606.00m);
    }

    [Fact]
    public async Task Price_breaks_and_availability_are_parsed()
    {
        IErpClient erp = Client();

        IReadOnlyList<ErpPriceBreak> breaks = await erp.ListPriceBreaksAsync("LAKESIDE", "LAP-8-PINE", "EA", Ct);
        IReadOnlyList<ErpStock> stock = await erp.GetAvailabilityAsync("LAP-8-PINE", Ct);
        IReadOnlyList<ErpStock> madeToOrder = await erp.GetAvailabilityAsync("ENTRY-DOOR-SYS", Ct);

        breaks.Select(priceBreak => priceBreak.MinQty).ShouldBe([6, 24, 96]);
        breaks[0].UnitPrice.ShouldBe(15.87m);
        stock.Select(level => (level.WarehouseId, level.Quantity)).ShouldBe([("WI1", 173), ("MN1", 46), ("PA1", 99)]);
        madeToOrder.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_business_error_raises_ErpBusinessException_with_code_and_field()
    {
        IErpClient erp = Client();

        ErpBusinessException failure = await Should.ThrowAsync<ErpBusinessException>(() => erp.GetPriceAsync("HOMETOWN", "NOPE", "EA", 1, Ct));

        failure.Code.ShouldBe("UNKNOWN_ITEM");
        failure.Field.ShouldBe("ITNO");
    }

    [Fact]
    public async Task A_batch_order_round_trips_through_head_lines_confirm_and_read_back()
    {
        IErpClient erp = Client();
        string batch = await erp.AddBatchHeadAsync(new ErpBatchHead("HOMETOWN", "W-000777", "PO-1", "Lake house", "HOMETOWN-YARD", "WI1", "USD"), Ct);

        string ponr = await erp.AddBatchLineAsync(batch, new ErpBatchLine("LAP-8-PINE", 3, "EA", 16.93m, "Lap siding", "W-000001/1"), Ct);
        string orderNumber = await erp.ConfirmAsync(batch, Ct);
        ErpHead head = await erp.GetHeadAsync(orderNumber, Ct);

        batch.ShouldStartWith("B");
        ponr.ShouldBe("1");
        orderNumber.ShouldStartWith("CO");
        head.CustomerOrderRef.ShouldBe("W-000777");
        head.CustomerId.ShouldBe("HOMETOWN");
    }

    [Fact]
    public async Task Reset_clears_the_ERP_orders()
    {
        IErpClient erp = Client();
        string batch = await erp.AddBatchHeadAsync(new ErpBatchHead("HOMETOWN", "W-000778", "PO-2", null, "HOMETOWN-YARD", "WI1", "USD"), Ct);
        await erp.AddBatchLineAsync(batch, new ErpBatchLine("LAP-8-PINE", 1, "EA", 16.93m, "Lap siding", "W-000001/1"), Ct);
        await erp.ConfirmAsync(batch, Ct);

        await erp.ResetAsync(Ct);

        using HttpClient inspector = await factory.CreateErpClientAsync();
        OrdersSnapshotDocument snapshot = await inspector.GetOrdersAsync();
        snapshot.Batches.ShouldBeEmpty();
        snapshot.Orders.ShouldBeEmpty();
    }

    [Fact]
    public async Task One_rejected_token_is_refreshed_once_and_the_call_succeeds()
    {
        IErpClient erp = Client();
        factory.RejectNextErpCalls = 1;

        ErpPrice price = await erp.GetPriceAsync("HOMETOWN", "ENTRY-DOOR-SYS", "EA", 1, Ct);

        price.UnitPrice.ShouldBe(634.00m);
    }

    [Fact]
    public async Task A_token_rejected_twice_means_the_ERP_is_unavailable()
    {
        IErpClient erp = Client();
        factory.RejectNextErpCalls = 2;

        await Should.ThrowAsync<ErpUnavailableException>(() => erp.GetPriceAsync("HOMETOWN", "ENTRY-DOOR-SYS", "EA", 1, Ct));
    }

    [Fact]
    public async Task A_transport_failure_means_the_ERP_is_unavailable()
    {
        IErpClient erp = Client();
        factory.ErpDown = true;
        try
        {
            await Should.ThrowAsync<ErpUnavailableException>(() => erp.GetPriceAsync("HOMETOWN", "ENTRY-DOOR-SYS", "EA", 1, Ct));
        }
        finally
        {
            factory.ErpDown = false;
        }
    }
}
