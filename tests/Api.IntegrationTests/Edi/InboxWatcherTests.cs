using DealerQuoteToOrder.Api.Edi;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace DealerQuoteToOrder.Api.IntegrationTests.Edi;

public sealed class InboxWatcherTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_file_the_processor_throws_on_is_moved_to_failed_with_a_timestamp_prefix()
    {
        using ApiFactory factory = new();
        using WebApplicationFactoryWith host = new(factory);
        string inbox = Path.Combine(factory.EdiRoot, "inbox", "BIGBOX");
        await File.WriteAllTextAsync(Path.Combine(inbox, "boom.edi"), "ISA*x", Ct);

        await WaitUntilAsync(() => Directory.Exists(Path.Combine(inbox, "failed")) && Directory.GetFiles(Path.Combine(inbox, "failed")).Length == 1);

        string moved = Path.GetFileName(Directory.GetFiles(Path.Combine(inbox, "failed")).Single());
        moved.ShouldEndWith("boom.edi");
        moved.Length.ShouldBeGreaterThan("boom.edi".Length);
        File.Exists(Path.Combine(inbox, "boom.edi")).ShouldBeFalse();
        host.Processor.Calls.ShouldBe(1);
    }

    [Fact]
    [Trait("DependsOn", "HandWritten")]
    public async Task A_file_that_fails_does_not_stop_the_next_file_from_being_processed()
    {
        using ApiFactory factory = new();
        using Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<ApiAssembly> host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddScoped<IEdiInboundProcessor>(provider => new FailsFor("a-broken", ActivatorUtilities.CreateInstance<EdiInboundProcessor>(provider)))));
        using HttpClient ops = await host.SignedInOpsAsync();
        string inbox = Path.Combine(factory.EdiRoot, "inbox", "BIGBOX");
        string clean = (await ops.GetFixturesAsync()).Single(fixture => fixture.Name == "clean").Content;
        await File.WriteAllTextAsync(Path.Combine(inbox, "a-broken.edi"), "ISA*x", Ct);
        await File.WriteAllTextAsync(Path.Combine(inbox, "b-clean.edi"), clean, Ct);

        EdiDocumentSummaryDocument inbound = await ops.WaitForInboundAsync("b-clean.edi");

        inbound.Status.ShouldBe("Ordered");
        string failed = Path.Combine(inbox, "failed");
        await WaitUntilAsync(() => Directory.Exists(failed) && Directory.GetFiles(failed).Length == 1);
        Path.GetFileName(Directory.GetFiles(failed).Single()).ShouldEndWith("a-broken.edi");
        File.Exists(Path.Combine(inbox, "a-broken.edi")).ShouldBeFalse();
        Directory.GetFiles(Path.Combine(inbox, "processed")).Select(Path.GetFileName).Single().ShouldEndWith("b-clean.edi");
        (await ops.ListDocumentsAsync("?direction=inbound&limit=500")).Select(document => document.FileName).ShouldBe(["b-clean.edi"]);
    }

    [Fact]
    public async Task A_file_that_cannot_be_moved_after_it_was_handled_is_handled_once_and_left_in_the_inbox()
    {
        using ApiFactory factory = new();
        using WebApplicationFactoryWith host = new(factory);
        string inbox = Path.Combine(factory.EdiRoot, "inbox", "BIGBOX");
        await File.WriteAllTextAsync(Path.Combine(inbox, "failed"), "a file where the failed folder should be", Ct);
        await File.WriteAllTextAsync(Path.Combine(inbox, "stuck.edi"), "ISA*x", Ct);

        await WaitUntilAsync(() => host.Processor.Calls == 1);
        await Task.Delay(400, Ct);

        host.Processor.Calls.ShouldBe(1);
        File.Exists(Path.Combine(inbox, "stuck.edi")).ShouldBeTrue();
    }

    [Fact]
    public async Task A_file_of_another_extension_or_a_part_file_is_left_alone()
    {
        using ApiFactory factory = new();
        using WebApplicationFactoryWith host = new(factory);
        string inbox = Path.Combine(factory.EdiRoot, "inbox", "BIGBOX");
        await File.WriteAllTextAsync(Path.Combine(inbox, "notes.md"), "hello", Ct);
        await File.WriteAllTextAsync(Path.Combine(inbox, "half.edi.part"), "ISA", Ct);
        await File.WriteAllTextAsync(Path.Combine(inbox, "go.edi"), "ISA*x", Ct);

        await WaitUntilAsync(() => host.Processor.Calls == 1);
        await Task.Delay(300, Ct);

        host.Processor.Calls.ShouldBe(1);
        File.Exists(Path.Combine(inbox, "notes.md")).ShouldBeTrue();
        File.Exists(Path.Combine(inbox, "half.edi.part")).ShouldBeTrue();
    }

    [Fact]
    public async Task Resetting_the_demo_clears_documents_files_and_the_processed_and_failed_folders()
    {
        using ApiFactory factory = new();
        using WebApplicationFactoryWith host = new(factory);
        string inbox = Path.Combine(factory.EdiRoot, "inbox", "BIGBOX");
        await File.WriteAllTextAsync(Path.Combine(inbox, "boom.edi"), "ISA*x", Ct);
        await WaitUntilAsync(() => Directory.Exists(Path.Combine(inbox, "failed")) && Directory.GetFiles(Path.Combine(inbox, "failed")).Length == 1);
        string outbox = Path.Combine(factory.EdiRoot, "outbox", "BIGBOX");
        await File.WriteAllTextAsync(Path.Combine(outbox, "old.997.edi"), "x", Ct);
        using HttpClient ops = await factory.SignedInOpsAsync();

        using HttpResponseMessage reset = await ops.PostAsync(new Uri("/api/v1/ops/reset", UriKind.Relative), content: null, Ct);

        reset.EnsureSuccessStatusCode();
        Directory.GetFiles(Path.Combine(inbox, "failed")).ShouldBeEmpty();
        Directory.GetFiles(outbox).ShouldBeEmpty();
        (await ops.ListDocumentsAsync()).ShouldBeEmpty();
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow + EdiClient.Patience;
        while (!condition())
        {
            if (DateTimeOffset.UtcNow > deadline)
            {
                throw new ShouldAssertException("The condition did not hold in time.");
            }

            await Task.Delay(25, Ct);
        }
    }

    private sealed class ThrowingProcessor : IEdiInboundProcessor
    {
        private int calls;

        public int Calls => Volatile.Read(ref calls);

        public Task<EdiProcessingResult> ProcessAsync(string partnerId, string fileName, string content, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref calls);
            throw new InvalidOperationException("boom");
        }
    }

    private sealed class FailsFor(string prefix, IEdiInboundProcessor inner) : IEdiInboundProcessor
    {
        public Task<EdiProcessingResult> ProcessAsync(string partnerId, string fileName, string content, CancellationToken cancellationToken) =>
            fileName.StartsWith(prefix, StringComparison.Ordinal)
                ? throw new InvalidOperationException("boom")
                : inner.ProcessAsync(partnerId, fileName, content, cancellationToken);
    }

    private sealed class WebApplicationFactoryWith : IDisposable
    {
        private readonly Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<ApiAssembly> host;

        public WebApplicationFactoryWith(ApiFactory factory)
        {
            Processor = new ThrowingProcessor();
            host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.AddSingleton<IEdiInboundProcessor>(Processor)));
            host.CreateClient().Dispose();
        }

        public ThrowingProcessor Processor { get; }

        public void Dispose() => host.Dispose();
    }
}
