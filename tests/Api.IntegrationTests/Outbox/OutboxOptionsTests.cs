using DealerQuoteToOrder.Api.Outbox;
using Microsoft.Extensions.Configuration;

namespace DealerQuoteToOrder.Api.IntegrationTests.Outbox;

public sealed class OutboxOptionsTests
{
    private static OutboxOptions From(params (string Key, string? Value)[] values) =>
        OutboxOptions.From(new ConfigurationBuilder().AddInMemoryCollection(values.Select(pair => new KeyValuePair<string, string?>(pair.Key, pair.Value))).Build());

    [Fact]
    public void Defaults_are_the_documented_ones()
    {
        OutboxOptions options = From();

        options.PollInterval.ShouldBe(TimeSpan.FromMilliseconds(500));
        options.MaxAttempts.ShouldBe(5);
        options.BaseDelay.ShouldBe(TimeSpan.FromSeconds(2));
        options.MaxDelay.ShouldBe(TimeSpan.FromSeconds(30));
        options.StaleLock.ShouldBe(TimeSpan.FromSeconds(60));
    }

    [Fact]
    public void Configured_values_are_read_and_bad_ones_fall_back()
    {
        OutboxOptions options = From(("Outbox:PollIntervalMs", "50"), ("Outbox:MaxAttempts", "3"), ("Outbox:BaseDelayMs", "20"), ("Outbox:MaxDelayMs", "0"), ("Outbox:StaleLockSeconds", "abc"));

        options.PollInterval.ShouldBe(TimeSpan.FromMilliseconds(50));
        options.MaxAttempts.ShouldBe(3);
        options.BaseDelay.ShouldBe(TimeSpan.FromMilliseconds(20));
        options.MaxDelay.ShouldBe(TimeSpan.FromSeconds(30));
        options.StaleLock.ShouldBe(TimeSpan.FromSeconds(60));
    }

    [Fact]
    public void The_delay_doubles_with_each_failure_and_stops_at_the_cap()
    {
        OutboxOptions options = From();

        TimeSpan[] delays = [.. Enumerable.Range(1, 6).Select(failures => options.DelayFor(failures, 0.5))];

        delays.Select(delay => delay.TotalMilliseconds).ShouldBe([2000d, 4000d, 8000d, 16000d, 30000d, 30000d]);
    }

    [Theory]
    [InlineData(0.0, 1600d)]
    [InlineData(0.5, 2000d)]
    [InlineData(1.0, 2400d)]
    public void The_jitter_moves_the_delay_by_at_most_twenty_percent(double jitter, double expectedMs)
    {
        From().DelayFor(1, jitter).TotalMilliseconds.ShouldBe(expectedMs, 0.001);
    }
}
