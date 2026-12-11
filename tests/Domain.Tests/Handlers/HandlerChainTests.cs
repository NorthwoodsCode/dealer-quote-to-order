using DealerQuoteToOrder.Domain.Handlers;

namespace DealerQuoteToOrder.Domain.Tests.Handlers;

public sealed class HandlerChainTests
{
    private sealed class RecordingHandler(int order, List<int> log, bool passOn = true) : HandlerBase<string, List<string>>
    {
        public override int Order => order;

        public override Task<List<string>> ExecuteAsync(string parameter, List<string> result, CancellationToken ct)
        {
            log.Add(Order);
            result.Add($"step-{Order}");
            return passOn ? NextAsync(parameter, result, ct) : Task.FromResult(result);
        }
    }

    [Fact]
    public void Build_orders_handlers_by_ascending_order_and_links_them()
    {
        List<int> log = [];
        RecordingHandler first = new(100, log);
        RecordingHandler second = new(200, log);
        RecordingHandler third = new(300, log);

        IHandler<string, List<string>> head = HandlerChainBuilder.Build<string, List<string>>([third, first, second]);

        head.ShouldBeSameAs(first);
        first.NextHandler.ShouldBeSameAs(second);
        second.NextHandler.ShouldBeSameAs(third);
        third.NextHandler.ShouldBeNull();
    }

    [Fact]
    public async Task Executing_the_first_handler_runs_all_in_order_and_returns_the_final_result()
    {
        List<int> log = [];
        IHandler<string, List<string>> head = HandlerChainBuilder.Build<string, List<string>>(
            [new RecordingHandler(300, log), new RecordingHandler(100, log), new RecordingHandler(200, log)]);

        List<string> result = await head.ExecuteAsync("input", [], TestContext.Current.CancellationToken);

        log.ShouldBe([100, 200, 300]);
        result.ShouldBe(["step-100", "step-200", "step-300"]);
    }

    [Fact]
    public async Task A_handler_that_does_not_call_next_stops_the_chain()
    {
        List<int> log = [];
        IHandler<string, List<string>> head = HandlerChainBuilder.Build<string, List<string>>(
            [new RecordingHandler(100, log), new RecordingHandler(200, log, passOn: false), new RecordingHandler(300, log)]);

        List<string> result = await head.ExecuteAsync("input", [], TestContext.Current.CancellationToken);

        log.ShouldBe([100, 200]);
        result.ShouldBe(["step-100", "step-200"]);
    }

    [Fact]
    public void Build_throws_when_two_handlers_share_an_order()
    {
        List<int> log = [];

        Should.Throw<InvalidOperationException>(
            () => HandlerChainBuilder.Build<string, List<string>>([new RecordingHandler(100, log), new RecordingHandler(100, log)]));
    }

    [Fact]
    public void Build_throws_on_an_empty_sequence()
    {
        Should.Throw<ArgumentException>(() => HandlerChainBuilder.Build<string, List<string>>([]));
    }

    [Fact]
    public async Task A_single_handlers_next_returns_the_result_unchanged()
    {
        List<int> log = [];
        RecordingHandler only = new(100, log);
        List<string> input = [];

        List<string> result = await only.ExecuteAsync("input", input, TestContext.Current.CancellationToken);

        result.ShouldBeSameAs(input);
        result.ShouldBe(["step-100"]);
    }
}
