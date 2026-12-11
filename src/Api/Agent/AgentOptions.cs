using System.Globalization;

namespace DealerQuoteToOrder.Api.Agent;

/// <summary>The caps and timings of the agent tool layer, read from the <c>Agent</c> configuration section.</summary>
/// <param name="MaxLineQuantity">Largest quantity one line may carry through a tool.</param>
/// <param name="MaxCartLines">Largest number of lines a tool may leave in the cart.</param>
/// <param name="RateLimitPerMinute">Tool calls per caller per minute before the limit answers 429.</param>
/// <param name="ReplayStepDelayMs">Pause before each call of a replay, so an audience can follow.</param>
public sealed record AgentOptions(int MaxLineQuantity, int MaxCartLines, int RateLimitPerMinute, int ReplayStepDelayMs)
{
    /// <summary>Reads <c>Agent:MaxLineQuantity</c>, <c>Agent:MaxCartLines</c>, <c>Agent:RateLimitPerMinute</c> and <c>Agent:ReplayStepDelayMs</c>; a missing or invalid value falls back to its default.</summary>
    public static AgentOptions From(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return new AgentOptions(
            Read(configuration["Agent:MaxLineQuantity"], 500, minimum: 1),
            Read(configuration["Agent:MaxCartLines"], 25, minimum: 1),
            Read(configuration["Agent:RateLimitPerMinute"], 60, minimum: 1),
            Read(configuration["Agent:ReplayStepDelayMs"], 600, minimum: 0));
    }

    private static int Read(string? text, int fallback, int minimum) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int value) && value >= minimum ? value : fallback;
}
