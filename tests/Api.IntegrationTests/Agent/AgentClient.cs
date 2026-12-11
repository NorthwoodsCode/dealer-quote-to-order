using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DealerQuoteToOrder.Api.IntegrationTests.Agent;

/// <summary>Helpers shared by the agent tests: dealer-token clients, the tool routes and the ops reads.</summary>
internal static class AgentClient
{
    public static readonly Uri Context = new("/api/v1/agent/context", UriKind.Relative);
    public static readonly Uri Cart = new("/api/v1/agent/cart", UriKind.Relative);
    public static readonly Uri CartLines = new("/api/v1/agent/cart/lines", UriKind.Relative);
    public static readonly Uri Prices = new("/api/v1/agent/prices", UriKind.Relative);
    public static readonly Uri Status = new("/api/v1/agent/status", UriKind.Relative);
    public static readonly Uri Settings = new("/api/v1/ops/agent/settings", UriKind.Relative);
    public static readonly Uri Reset = new("/api/v1/ops/reset", UriKind.Relative);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>The token the Api derives for the customer from the test admin token.</summary>
    public static string DealerToken(string customerId) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(ApiFactory.AdminToken), Encoding.UTF8.GetBytes(customerId)));

    /// <summary>A client that authenticates with the customer's dealer token, optionally naming its channel.</summary>
    public static HttpClient DealerClient(this WebApplicationFactory<ApiAssembly> host, string customerId, string? channel = null)
    {
        HttpClient client = host.CreateClient();
        client.UseBearer(DealerToken(customerId));
        if (channel is not null)
        {
            client.DefaultRequestHeaders.Add("X-Agent-Channel", channel);
        }

        return client;
    }

    /// <summary>A client that authenticates with the admin token.</summary>
    public static HttpClient AdminClient(this WebApplicationFactory<ApiAssembly> host)
    {
        HttpClient client = host.CreateClient();
        client.UseBearer(ApiFactory.AdminToken);
        return client;
    }

    /// <summary>Resets the demo as the admin, so the audit log, carts and marks start clean.</summary>
    public static async Task ResetAsync(this WebApplicationFactory<ApiAssembly> host)
    {
        using HttpClient admin = host.AdminClient();
        using HttpResponseMessage response = await admin.PostAsync(Reset, content: null, Ct);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Calls set_cart_lines with the changes.</summary>
    public static Task<HttpResponseMessage> SetLinesAsync(this HttpClient client, params object[] changes) =>
        client.PutAsJsonAsync(CartLines, new { changes }, Ct);

    /// <summary>An add change.</summary>
    public static object Add(string productId, string uom, int qty) => new { action = "add", productId, uom, qty };

    /// <summary>Reads the audit log, newest first, through the admin token.</summary>
    public static async Task<List<AgentAuditEntryDocument>> AuditAsync(this WebApplicationFactory<ApiAssembly> host, string query = "")
    {
        using HttpClient admin = host.AdminClient();
        using HttpResponseMessage response = await admin.GetAsync(new Uri("/api/v1/ops/agent/audit" + query, UriKind.Relative), Ct);
        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);
        return await response.ReadAsync<List<AgentAuditEntryDocument>>();
    }

    /// <summary>Reads the status route with the client's credentials.</summary>
    public static async Task<AgentStatusDocument> StatusAsync(this HttpClient client)
    {
        using HttpResponseMessage response = await client.GetAsync(Status, Ct);
        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);
        return await response.ReadAsync<AgentStatusDocument>();
    }

    /// <summary>Sets the kill switch and the WebMCP flag through the ops route.</summary>
    public static async Task SetSwitchesAsync(this WebApplicationFactory<ApiAssembly> host, bool? toolsEnabled = null, bool? webMcpEnabled = null)
    {
        using HttpClient admin = host.AdminClient();
        using HttpResponseMessage response = await admin.PutAsJsonAsync(Settings, new { toolsEnabled, webMcpEnabled }, Ct);
        response.EnsureSuccessStatusCode();
    }
}
