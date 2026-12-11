using DealerQuoteToOrder.Api.Agent;
using DealerQuoteToOrder.Api.Edi;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Agent;

public sealed class EvalReplayTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static TheoryData<string> TaskIds
    {
        get
        {
            TheoryData<string> ids = [];
            foreach (EvalTask task in Catalog().Tasks)
            {
                ids.Add(task.Id);
            }

            return ids;
        }
    }

    private static EvalTaskCatalog Catalog() =>
        new(Path.Combine(EdiOptions.FindRepositoryRoot(AppContext.BaseDirectory) ?? throw new InvalidOperationException("No repository root."), "evals"));

    [Fact]
    public void The_catalog_holds_the_ten_recorded_tasks()
    {
        Catalog().Tasks.Select(task => task.Id).ShouldBe(
        [
            "add-sealant-carton",
            "add-white-caulk",
            "configurable-refused",
            "cross-customer-denied",
            "lakeside-pine-trim-packs",
            "over-cap-rejected",
            "reorder-as-is",
            "reorder-swap-double",
            "reorder-then-remove-casing",
            "update-trim-quantity",
        ]);
    }

    [Theory]
    [MemberData(nameof(TaskIds))]
    public async Task A_recorded_task_replays_to_its_expected_cart(string taskId)
    {
        factory.ErpDown = false;
        EvalTask task = Catalog().Find(taskId).ShouldNotBeNull();
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();

        EvalResult result = await scope.ServiceProvider.GetRequiredService<EvalRunner>().RunAsync(task, Ct);

        result.Failures.ShouldBeEmpty();
        result.Passed.ShouldBeTrue();
    }

    [Fact]
    public async Task The_replay_leaves_audit_rows_on_the_replay_channel_tagged_with_the_task()
    {
        await factory.ResetAsync();
        EvalTask task = Catalog().Find("reorder-swap-double").ShouldNotBeNull();
        await using (AsyncServiceScope scope = factory.Services.CreateAsyncScope())
        {
            (await scope.ServiceProvider.GetRequiredService<EvalRunner>().RunAsync(task, Ct)).Passed.ShouldBeTrue();
        }

        List<AgentAuditEntryDocument> rows = await factory.AuditAsync("?channel=replay");

        rows.Count.ShouldBe(task.Transcript.Count);
        rows.ShouldAllBe(row => row.ReplayTaskId == "reorder-swap-double" && row.CustomerId == "HOMETOWN" && row.Outcome == "ok");
    }

    [Fact]
    public async Task The_command_line_replay_prints_PASS_per_task_and_exits_zero()
    {
        factory.ErpDown = false;
        using StringWriter output = new();

        int exitCode = await EvalsReplayCommand.RunAsync(factory.Services, taskId: null, output, Ct);

        exitCode.ShouldBe(EvalsReplayCommand.Passed);
        string text = output.ToString();
        text.ShouldContain("PASS  reorder-swap-double");
        text.ShouldContain("10 of 10 tasks passed.");
        text.ShouldNotContain("FAIL");
    }

    [Fact]
    public async Task The_command_line_replay_exits_one_for_an_unknown_task()
    {
        using StringWriter output = new();

        int exitCode = await EvalsReplayCommand.RunAsync(factory.Services, "no-such-task", output, Ct);

        exitCode.ShouldBe(EvalsReplayCommand.Failed);
        output.ToString().ShouldContain("No eval task 'no-such-task'");
    }

    [Fact]
    public async Task The_command_line_replay_exits_two_when_the_ERP_is_down()
    {
        factory.ErpDown = true;
        try
        {
            using StringWriter output = new();

            int exitCode = await EvalsReplayCommand.RunAsync(factory.Services, "reorder-as-is", output, Ct);

            exitCode.ShouldBe(EvalsReplayCommand.ErpUnreachable);
            output.ToString().ShouldContain("did not answer");
        }
        finally
        {
            factory.ErpDown = false;
        }
    }

    [Theory]
    [InlineData("CLI arguments", "evals replay", true, null)]
    [InlineData("CLI arguments with a task", "evals replay reorder-as-is", true, "reorder-as-is")]
    [InlineData("other CLI arguments", "edi certify BIGBOX", false, null)]
    public void The_command_line_arguments_are_recognised(string name, string line, bool matches, string? taskId)
    {
        EvalsReplayCommand.TryParse(line.Split(' '), out string? parsed).ShouldBe(matches, name);
        parsed.ShouldBe(taskId);
    }
}
