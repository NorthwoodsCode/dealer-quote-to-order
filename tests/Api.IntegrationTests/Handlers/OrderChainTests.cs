using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Erp;
using DealerQuoteToOrder.Api.Extensions;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using DealerQuoteToOrder.Domain.Carts;
using DealerQuoteToOrder.Domain.Handlers;
using DealerQuoteToOrder.Domain.Orders;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Handlers;

public sealed class OrderChainTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static SubmitOrderParameter Parameter(string customerId, string shipToId, string po = "PO-C-1", string? jobName = null, params CartLine[] lines) =>
        new(
            new Cart(Guid.NewGuid(), customerId, shipToId, lines),
            OrderSource.Web,
            "chain-" + Guid.NewGuid().ToString("N"),
            po,
            jobName,
            null,
            customerId,
            shipToId,
            customerId == "LAKESIDE" ? "buyer@lakeside.demo" : "buyer@hometown.demo");

    private static CartLine Plain(string productId = "LAP-8-PINE", int qty = 2) => new(Guid.NewGuid(), productId, "EA", qty, null);

    private static async Task<(SubmitOrderResult Result, IReadOnlyList<int> Orders)> RunAsync(WebApplicationFactory<ApiAssembly> host, SubmitOrderParameter parameter)
    {
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        List<IHandler<SubmitOrderParameter, SubmitOrderResult>> handlers = [.. scope.ServiceProvider.GetServices<IHandler<SubmitOrderParameter, SubmitOrderResult>>()];
        SubmitOrderResult result = await HandlerChainBuilder.Build(handlers).ExecuteAsync(parameter, new SubmitOrderResult(), Ct);
        return (result, [.. handlers.Select(handler => handler.Order).Order()]);
    }

    private static string DefaultShipTo(string customerId) =>
        DealerQuoteToOrder.Domain.Seed.SeedData.Load().Customers.Single(customer => customer.Id == customerId).DefaultShipTo.Id;

    private WebApplicationFactory<ApiAssembly> WithoutLakesideExtension() =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Remove(services.Single(descriptor => descriptor.ImplementationType == typeof(RequireJobNameForLakeside)))));

    [Fact]
    public async Task The_chain_runs_in_ascending_order_and_the_extension_slots_in_between_without_touching_base_handlers()
    {
        factory.ErpDown = false;
        (SubmitOrderResult result, IReadOnlyList<int> orders) = await RunAsync(factory, Parameter("HOMETOWN", DefaultShipTo("HOMETOWN"), lines: Plain()));

        orders.ShouldBe([500, 600, 650, 700, 800, 900]);
        result.Timeline.ShouldBe(["ValidateCart", "RepriceFromErp", "RequireJobNameForLakeside", "ApplyPoRules", "PersistOrder", "EnqueueOutbox"]);
        result.Failed.ShouldBeFalse();
        result.Order.ShouldNotBeNull().Status.ShouldBe(OrderStatus.Queued);
        result.Order.Lines.ShouldHaveSingleItem().UnitPrice.ShouldBe(16.93m);
        result.OutboxMessageId.ShouldNotBeNull();
    }

    [Fact]
    public async Task Registering_the_extension_changes_the_outcome_for_LAKESIDE_and_leaves_everyone_else_alone()
    {
        factory.ErpDown = false;
        string lakesideShipTo = DefaultShipTo("LAKESIDE");
        using WebApplicationFactory<ApiAssembly> without = WithoutLakesideExtension();

        (SubmitOrderResult with, IReadOnlyList<int> withOrders) = await RunAsync(factory, Parameter("LAKESIDE", lakesideShipTo, lines: Plain()));
        (SubmitOrderResult plain, IReadOnlyList<int> withoutOrders) = await RunAsync(without, Parameter("LAKESIDE", lakesideShipTo, lines: Plain()));
        (SubmitOrderResult hometown, _) = await RunAsync(factory, Parameter("HOMETOWN", DefaultShipTo("HOMETOWN"), lines: Plain()));

        withOrders.ShouldContain(650);
        withoutOrders.ShouldNotContain(650);
        with.Failed.ShouldBeTrue();
        with.Errors.ShouldBe(["jobName: LAKESIDE orders need a job name."]);
        with.Order.ShouldBeNull();
        with.Timeline.ShouldBe(["ValidateCart", "RepriceFromErp", "RequireJobNameForLakeside", "ApplyPoRules", "PersistOrder"]);
        plain.Failed.ShouldBeFalse();
        plain.Order.ShouldNotBeNull();
        hometown.Failed.ShouldBeFalse();
    }

    [Fact]
    public async Task A_failed_chain_breaks_at_PersistOrder_and_stores_nothing()
    {
        factory.ErpDown = false;
        await using AsyncServiceScope probe = factory.Services.CreateAsyncScope();
        AppDbContext db = probe.ServiceProvider.GetRequiredService<AppDbContext>();
        int before = await db.Orders.CountAsync(Ct);

        (SubmitOrderResult result, _) = await RunAsync(factory, Parameter("HOMETOWN", DefaultShipTo("HOMETOWN"), po: "bad#po", lines: Plain()));

        result.Errors.ShouldBe(["poNumber: A PO number may contain letters, digits, spaces, dashes, slashes and dots only."]);
        result.Timeline.Last().ShouldBe("PersistOrder");
        result.Timeline.ShouldNotContain("EnqueueOutbox");
        result.Order.ShouldBeNull();
        result.OutboxMessageId.ShouldBeNull();
        (await db.Orders.CountAsync(Ct)).ShouldBe(before);
    }

    [Fact]
    public async Task Every_validation_problem_is_reported_in_one_pass()
    {
        factory.ErpDown = false;
        CartLine badUnit = new(Guid.NewGuid(), "ENTRY-DOOR-SYS", "CT", 1, null);
        CartLine badQty = new(Guid.NewGuid(), "LAP-8-PINE", "EA", 10000, null);
        CartLine unknown = new(Guid.NewGuid(), "NOPE", "EA", 1, null);
        CartLine unconfigured = new(Guid.NewGuid(), "ENTRY-DOOR-SYS", "EA", 1, null);

        (SubmitOrderResult result, _) = await RunAsync(factory, Parameter("HOMETOWN", "LAKESIDE-YARD", po: new string('P', 21), jobName: new string('J', 31), lines: [badUnit, badQty, unknown, unconfigured]));

        result.Errors.Count(error => error.StartsWith("cart: ", StringComparison.Ordinal)).ShouldBe(5);
        result.Errors.ShouldContain(error => error.StartsWith("shipTo: ", StringComparison.Ordinal));
        result.Errors.ShouldContain(error => error.StartsWith("poNumber: ", StringComparison.Ordinal));
        result.Errors.ShouldContain(error => error.StartsWith("jobName: ", StringComparison.Ordinal));
        result.Timeline.ShouldNotContain("EnqueueOutbox");
    }

    [Fact]
    public async Task An_empty_cart_is_reported_by_ValidateCart()
    {
        factory.ErpDown = false;

        (SubmitOrderResult result, _) = await RunAsync(factory, Parameter("HOMETOWN", DefaultShipTo("HOMETOWN")));

        result.Errors.ShouldContain("cart: The cart is empty.");
        result.PricedLines.ShouldBeEmpty();
    }

    [Fact]
    public async Task Repricing_stores_the_priced_lines_and_marks_stale_prices()
    {
        factory.ErpDown = false;
        string shipTo = DefaultShipTo("HOMETOWN");
        await RunAsync(factory, Parameter("HOMETOWN", shipTo, lines: Plain("LAP-8-SLATE", 5)));
        factory.ErpDown = true;
        try
        {
            (SubmitOrderResult stale, _) = await RunAsync(factory, Parameter("HOMETOWN", shipTo, lines: Plain("LAP-8-SLATE", 5)));

            stale.PriceConfirmedAtDispatch.ShouldBeTrue();
            stale.PricedLines.ShouldHaveSingleItem().ExtendedPrice.ShouldBe(84.65m);
            stale.Order.ShouldNotBeNull();

            await Should.ThrowAsync<ErpUnavailableException>(() => RunAsync(factory, Parameter("HOMETOWN", shipTo, lines: Plain("LAP-8-BIRCH", 77))));
        }
        finally
        {
            factory.ErpDown = false;
        }
    }
}
