using System.IO.Pipes;
using System.Net;
using System.Reflection;
using System.Text.Json;
using DealerQuoteToOrder.Api.Agent;
using DealerQuoteToOrder.Api.Edi;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using DealerQuoteToOrder.McpServer;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using SdkServer = ModelContextProtocol.Server.McpServer;

namespace DealerQuoteToOrder.Api.IntegrationTests.Agent;

/// <summary>
/// Gate 1 over MCP: the real <see cref="StorefrontTools"/> behind an in-process MCP server on pipe streams, an MCP client driving task 01's
/// recorded transcript, and the Api's own view of what happened.
/// </summary>
public sealed class McpServerTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly string[] ToolNames =
    [
        "get_cart",
        "get_order_status",
        "get_price_and_availability",
        "get_session_context",
        "list_recent_orders",
        "search_products",
        "set_cart_lines",
    ];

    private static EvalTask Task01() =>
        new EvalTaskCatalog(Path.Combine(EdiOptions.FindRepositoryRoot(AppContext.BaseDirectory) ?? throw new InvalidOperationException("No repository root."), "evals"))
            .Find("reorder-swap-double").ShouldNotBeNull();

    /// <summary>Everything one test needs: the client, the server it talks to and the pipes between them.</summary>
    private sealed class Session : IAsyncDisposable
    {
        private readonly List<IDisposable> _owned = [];
        private readonly SdkServer _server;

        public McpClient Client { get; }

        private Session(SdkServer server, McpClient client, List<IDisposable> owned)
        {
            _server = server;
            Client = client;
            _owned = owned;
        }

        public static async Task<Session> StartAsync(HttpClient api)
        {
            // Two one-way pipes: client to server and server to client.
            AnonymousPipeServerStream clientToServerWrite = new(PipeDirection.Out);
            AnonymousPipeClientStream clientToServerRead = new(PipeDirection.In, clientToServerWrite.ClientSafePipeHandle);
            AnonymousPipeServerStream serverToClientWrite = new(PipeDirection.Out);
            AnonymousPipeClientStream serverToClientRead = new(PipeDirection.In, serverToClientWrite.ClientSafePipeHandle);
            List<IDisposable> owned = [clientToServerWrite, clientToServerRead, serverToClientWrite, serverToClientRead];

            McpServerOptions options = new() { ToolCollection = [] };
            StorefrontTools target = new(api);
            foreach (MethodInfo method in typeof(StorefrontTools).GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (method.GetCustomAttribute<McpServerToolAttribute>() is not null)
                {
                    options.ToolCollection.Add(McpServerTool.Create(method, target));
                }
            }

            SdkServer server = SdkServer.Create(new StreamServerTransport(clientToServerRead, serverToClientWrite, "storefront-test"), options);
            _ = server.RunAsync(Ct);
            McpClient client = await McpClient.CreateAsync(new StreamClientTransport(clientToServerWrite, serverToClientRead), cancellationToken: Ct);
            return new Session(server, client, owned);
        }

        public async ValueTask DisposeAsync()
        {
            await Client.DisposeAsync();
            await _server.DisposeAsync();
            foreach (IDisposable stream in _owned)
            {
                stream.Dispose();
            }
        }
    }

    private async Task<HttpClient> DealerApiAsync(string customerId)
    {
        using HttpClient admin = factory.AdminClient();
        using HttpResponseMessage response = await admin.GetAsync(new Uri("/api/v1/ops/agent/tokens", UriKind.Relative), Ct);
        string token = (await response.ReadAsync<List<DealerTokenDocument>>()).Single(entry => entry.CustomerId == customerId).Token;
        HttpClient api = factory.CreateClient();
        api.UseBearer(token);
        return api;
    }

    private static IReadOnlyDictionary<string, object?>? Arguments(EvalStep step) =>
        step.Arguments is { ValueKind: JsonValueKind.Object } arguments
            ? arguments.EnumerateObject().ToDictionary(property => property.Name, property => (object?)property.Value.Clone())
            : null;

    private static string TextOf(CallToolResult result) => string.Concat(result.Content.OfType<TextContentBlock>().Select(block => block.Text));

    [Fact]
    public async Task The_server_lists_the_seven_tools_with_read_only_and_consequential_annotations()
    {
        using HttpClient api = await DealerApiAsync("HOMETOWN");
        await using Session session = await Session.StartAsync(api);

        IList<McpClientTool> tools = await session.Client.ListToolsAsync(cancellationToken: Ct);

        tools.Select(tool => tool.Name).Order().ToArray().ShouldBe(ToolNames);
        foreach (McpClientTool tool in tools)
        {
            ToolAnnotations annotations = tool.ProtocolTool.Annotations.ShouldNotBeNull();
            annotations.OpenWorldHint.ShouldBe(false);
            annotations.DestructiveHint.ShouldBe(false);
            annotations.ReadOnlyHint.ShouldBe(tool.Name != "set_cart_lines");
            tool.Description.ShouldContain("no submit tool");
        }

        tools.Single(tool => tool.Name == "search_products").Description.ShouldContain("untrusted");
    }

    [Fact]
    public async Task Task_one_over_MCP_prepares_the_cart_submits_nothing_and_leaves_one_ok_mcp_audit_row_per_call()
    {
        await factory.ResetAsync();
        EvalTask task = Task01();
        using HttpClient api = await DealerApiAsync("HOMETOWN");
        await using Session session = await Session.StartAsync(api);

        foreach (EvalStep step in task.Transcript)
        {
            CallToolResult result = await session.Client.CallToolAsync(step.Tool, Arguments(step), cancellationToken: Ct);

            result.IsError.ShouldNotBe(true, $"{step.Tool}: {TextOf(result)}");
        }

        // The storefront's own view, through the buyer's session: the dealer token reaches only the agent routes.
        using HttpClient buyer = await factory.SignedInKeepingCartAsync("buyer@hometown.demo");
        using HttpResponseMessage cartResponse = await buyer.GetAsync(StorefrontClient.Cart, Ct);
        CartDocument cart = await cartResponse.ReadAsync<CartDocument>();
        cart.AgentPrepared.ShouldBeTrue();
        cart.Lines.Select(line => (line.ProductId, line.Uom, line.Qty, line.UnitPrice))
            .ShouldBe(task.ExpectedCart.Lines.Select(line => (line.ProductId, line.Uom, line.Qty, (decimal?)line.UnitPrice)), ignoreOrder: true);

        using HttpResponseMessage ordersResponse = await buyer.GetAsync(StorefrontClient.Orders, Ct);
        (await ordersResponse.ReadAsync<List<OrderSummaryDocument>>()).Select(order => order.WebOrderNumber).ShouldBe(["W-000990"]);

        List<AgentAuditEntryDocument> rows = await factory.AuditAsync();
        rows.Count.ShouldBe(task.Transcript.Count);
        rows.ShouldAllBe(row => row.Channel == "mcp" && row.Outcome == "ok" && row.CustomerId == "HOMETOWN");
        rows.Select(row => row.Tool).Order().ShouldBe(task.Transcript.Select(step => step.Tool).Order());
    }

    [Fact]
    public async Task A_rejected_change_comes_back_as_an_error_result_not_an_exception_and_leaves_the_cart_alone()
    {
        await factory.ResetAsync();
        using HttpClient api = await DealerApiAsync("HOMETOWN");
        await using Session session = await Session.StartAsync(api);
        Dictionary<string, object?> arguments = new()
        {
            ["changes"] = new[] { new { action = "add", productId = "SEALANT-CLR", uom = "EA", qty = 5000 } },
        };

        CallToolResult result = await session.Client.CallToolAsync("set_cart_lines", arguments, cancellationToken: Ct);

        result.IsError.ShouldBe(true);
        TextOf(result).ShouldStartWith("400 ");
        using HttpClient buyer = await factory.SignedInKeepingCartAsync("buyer@hometown.demo");
        using HttpResponseMessage cartResponse = await buyer.GetAsync(StorefrontClient.Cart, Ct);
        (await cartResponse.ReadAsync<CartDocument>()).Lines.ShouldBeEmpty();
    }

    [Fact]
    public async Task Another_customers_order_comes_back_as_a_403_error_result()
    {
        await factory.ResetAsync();
        using HttpClient api = await DealerApiAsync("LAKESIDE");
        await using Session session = await Session.StartAsync(api);

        CallToolResult result = await session.Client.CallToolAsync("get_order_status", new Dictionary<string, object?> { ["webOrderNumber"] = "W-000990" }, cancellationToken: Ct);

        result.IsError.ShouldBe(true);
        TextOf(result).ShouldStartWith("403 ");
        (await factory.AuditAsync()).Single().Outcome.ShouldBe("denied");
    }

    [Fact]
    public async Task With_the_kill_switch_off_a_tool_call_comes_back_as_an_error_result_with_the_disabled_text()
    {
        await factory.ResetAsync();
        using HttpClient api = await DealerApiAsync("HOMETOWN");
        await using Session session = await Session.StartAsync(api);
        await factory.SetSwitchesAsync(toolsEnabled: false);
        try
        {
            CallToolResult result = await session.Client.CallToolAsync("get_cart", cancellationToken: Ct);

            result.IsError.ShouldBe(true);
            TextOf(result).ShouldStartWith(((int)HttpStatusCode.ServiceUnavailable).ToString(System.Globalization.CultureInfo.InvariantCulture));
            TextOf(result).ShouldContain("disabled", Case.Insensitive);
            (await factory.AuditAsync()).Single().Outcome.ShouldBe("disabled");
        }
        finally
        {
            await factory.SetSwitchesAsync(toolsEnabled: true);
        }
    }

    [Fact]
    public async Task An_unreachable_Api_comes_back_as_an_error_result()
    {
        using HttpClient dead = new(new ThrowingHandler()) { BaseAddress = new Uri("http://api.invalid") };
        await using Session session = await Session.StartAsync(dead);

        CallToolResult result = await session.Client.CallToolAsync("get_cart", cancellationToken: Ct);

        result.IsError.ShouldBe(true);
        TextOf(result).ShouldContain("could not be reached");
    }

    private sealed class ThrowingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("connection refused");
    }
}
