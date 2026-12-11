using System.Text.Json;
using DealerQuoteToOrder.Api.Contracts;

namespace DealerQuoteToOrder.Api.Agent;

/// <summary>Calls a tool by name with its arguments as JSON, the way a recorded transcript does; goes through <see cref="AgentToolService"/> like every other caller.</summary>
public sealed class AgentToolInvoker(AgentToolService tools)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Runs the tool. Arguments that do not fit the tool's input are rejected and audited.</summary>
    /// <param name="caller">Who calls and through which channel.</param>
    /// <param name="tool">The tool to call.</param>
    /// <param name="arguments">The arguments object; null or undefined means none.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<AgentCallResult> InvokeAsync(AgentCaller caller, AgentTool tool, JsonElement? arguments, CancellationToken cancellationToken)
    {
        string raw = arguments is { ValueKind: not JsonValueKind.Undefined } element ? element.GetRawText() : "{}";
        try
        {
            return tool switch
            {
                AgentTool.GetSessionContext => await tools.GetSessionContextAsync(caller, cancellationToken),
                AgentTool.GetCart => await tools.GetCartAsync(caller, cancellationToken),
                AgentTool.SearchProducts => await Search(caller, raw, cancellationToken),
                AgentTool.ListRecentOrders => await tools.ListRecentOrdersAsync(caller, Read<LimitArguments>(raw).Limit, cancellationToken),
                AgentTool.GetOrderStatus => await tools.GetOrderStatusAsync(caller, Read<OrderArguments>(raw).WebOrderNumber, cancellationToken),
                AgentTool.GetPriceAndAvailability => await tools.GetPriceAndAvailabilityAsync(caller, Read<PricingRequest>(raw), cancellationToken),
                _ => await tools.SetCartLinesAsync(caller, Read<SetCartLinesRequest>(raw), cancellationToken),
            };
        }
        catch (JsonException exception)
        {
            return await tools.RejectArgumentsAsync(caller, tool, raw, $"The arguments do not match the tool's input: {exception.Message}", cancellationToken);
        }
    }

    private async Task<AgentCallResult> Search(AgentCaller caller, string raw, CancellationToken cancellationToken)
    {
        SearchArguments arguments = Read<SearchArguments>(raw);
        return await tools.SearchProductsAsync(caller, arguments.Q, arguments.Limit, cancellationToken);
    }

    private static T Read<T>(string raw) =>
        JsonSerializer.Deserialize<T>(raw, Json) ?? throw new JsonException("The arguments must be a JSON object.");

    private sealed record SearchArguments(string? Q, int? Limit);

    private sealed record LimitArguments(int? Limit);

    private sealed record OrderArguments(string? WebOrderNumber);
}
