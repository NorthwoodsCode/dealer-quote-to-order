using DealerQuoteToOrder.McpServer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

string? apiUrl = Environment.GetEnvironmentVariable("API_URL");
string? dealerToken = Environment.GetEnvironmentVariable("DEALER_TOKEN");
if (string.IsNullOrWhiteSpace(apiUrl) || string.IsNullOrWhiteSpace(dealerToken)
    || !Uri.TryCreate(apiUrl, UriKind.Absolute, out Uri? apiBase))
{
    await Console.Error.WriteLineAsync(
        "The MCP server needs API_URL (an absolute URL such as http://localhost:5080) and DEALER_TOKEN (a per-dealer demo token) in its environment. "
        + "./dev.sh prints the tokens; the Api's /api/v1/ops/agent/tokens route lists them.");
    return 2;
}

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

// Standard output carries the protocol, so every log line goes to standard error.
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Services.AddSingleton(_ =>
{
    HttpClient client = new() { BaseAddress = apiBase, Timeout = TimeSpan.FromSeconds(30) };
    client.DefaultRequestHeaders.Authorization = new("Bearer", dealerToken);
    client.DefaultRequestHeaders.Accept.Add(new("application/json"));
    return client;
});
builder.Services.AddMcpServer().WithStdioServerTransport().WithTools<StorefrontTools>();

await builder.Build().RunAsync().ConfigureAwait(false);
return 0;
