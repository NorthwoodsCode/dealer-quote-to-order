namespace DealerQuoteToOrder.Api.Agent;

/// <summary>The seven tools; there is deliberately no submit tool.</summary>
public enum AgentTool
{
    /// <summary>Who the agent acts for and what it may do.</summary>
    GetSessionContext,

    /// <summary>Catalog search without prices.</summary>
    SearchProducts,

    /// <summary>Contract prices and stock for a few lines.</summary>
    GetPriceAndAvailability,

    /// <summary>The customer's current cart.</summary>
    GetCart,

    /// <summary>The customer's orders, newest first.</summary>
    ListRecentOrders,

    /// <summary>One order with its lines and timeline.</summary>
    GetOrderStatus,

    /// <summary>Add, update or remove cart lines.</summary>
    SetCartLines,
}

/// <summary>Which client called a tool.</summary>
public enum AgentChannel
{
    /// <summary>The MCP server.</summary>
    Mcp,

    /// <summary>WebMCP tools registered by the storefront page.</summary>
    WebMcp,

    /// <summary>The server's own replay of a recorded transcript.</summary>
    Replay,

    /// <summary>A direct API call.</summary>
    Api,
}

/// <summary>How a tool call ended.</summary>
public enum AgentAuditOutcome
{
    /// <summary>The call succeeded.</summary>
    Ok,

    /// <summary>Another customer's data was asked for, or the caller has no customer scope.</summary>
    Denied,

    /// <summary>The input failed validation or a cap.</summary>
    Rejected,

    /// <summary>The kill switch was off.</summary>
    Disabled,

    /// <summary>The caller went over the per-minute limit.</summary>
    RateLimited,

    /// <summary>The tool failed.</summary>
    Error,
}

/// <summary>Wire spellings of the agent enums, as the storefront contract names them.</summary>
public static class AgentWire
{
    private static readonly (AgentTool Tool, string Wire)[] Tools =
    [
        (AgentTool.GetSessionContext, "get_session_context"),
        (AgentTool.SearchProducts, "search_products"),
        (AgentTool.GetPriceAndAvailability, "get_price_and_availability"),
        (AgentTool.GetCart, "get_cart"),
        (AgentTool.ListRecentOrders, "list_recent_orders"),
        (AgentTool.GetOrderStatus, "get_order_status"),
        (AgentTool.SetCartLines, "set_cart_lines"),
    ];

    /// <summary>The tool's snake-case name.</summary>
    public static string ToWire(this AgentTool tool) => Tools.Single(entry => entry.Tool == tool).Wire;

    /// <summary>Parses a snake-case tool name; false for anything else.</summary>
    public static bool TryParseTool(string? wire, out AgentTool tool)
    {
        foreach ((AgentTool candidate, string name) in Tools)
        {
            if (string.Equals(name, wire, StringComparison.Ordinal))
            {
                tool = candidate;
                return true;
            }
        }

        tool = default;
        return false;
    }

    /// <summary>The channel's lower-case name.</summary>
    public static string ToWire(this AgentChannel channel) => channel switch
    {
        AgentChannel.Mcp => "mcp",
        AgentChannel.WebMcp => "webmcp",
        AgentChannel.Replay => "replay",
        _ => "api",
    };

    /// <summary>Parses a channel name; false for anything else.</summary>
    public static bool TryParseChannel(string? wire, out AgentChannel channel)
    {
        foreach (AgentChannel candidate in Enum.GetValues<AgentChannel>())
        {
            if (string.Equals(candidate.ToWire(), wire, StringComparison.Ordinal))
            {
                channel = candidate;
                return true;
            }
        }

        channel = default;
        return false;
    }

    /// <summary>The outcome's camel-case name.</summary>
    public static string ToWire(this AgentAuditOutcome outcome) => outcome switch
    {
        AgentAuditOutcome.RateLimited => "rateLimited",
        _ => outcome.ToString().ToLowerInvariant(),
    };

    /// <summary>Parses an outcome name; false for anything else.</summary>
    public static bool TryParseOutcome(string? wire, out AgentAuditOutcome outcome)
    {
        foreach (AgentAuditOutcome candidate in Enum.GetValues<AgentAuditOutcome>())
        {
            if (string.Equals(candidate.ToWire(), wire, StringComparison.Ordinal))
            {
                outcome = candidate;
                return true;
            }
        }

        outcome = default;
        return false;
    }
}
