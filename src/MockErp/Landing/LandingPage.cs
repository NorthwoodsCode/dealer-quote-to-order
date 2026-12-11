namespace DealerQuoteToOrder.MockErp.Landing;

/// <summary><c>GET /</c>: a human-readable page that says what this service is and is not.</summary>
public static class LandingPage
{
    private const string Html = """
        <!doctype html>
        <html lang="en">
        <head>
          <meta charset="utf-8">
          <meta name="viewport" content="width=device-width, initial-scale=1">
          <title>MockErp</title>
          <style>
            body { font: 16px/1.5 system-ui, sans-serif; margin: 2rem auto; max-width: 42rem; padding: 0 1rem; color: #1f2933; }
            .badge { display: inline-block; padding: .2rem .6rem; border-radius: .4rem; font-weight: 600; font-size: .85rem; }
            .demo { background: #fde68a; color: #4a3b00; }
            .simulated { background: #cbd5e1; color: #1f2933; margin-left: .5rem; }
            code { background: #f1f5f9; padding: .1rem .3rem; border-radius: .25rem; }
            table { border-collapse: collapse; width: 100%; }
            td, th { text-align: left; padding: .4rem .6rem; border-bottom: 1px solid #e2e8f0; }
          </style>
        </head>
        <body>
          <p><span class="badge demo">Demo: fictional company and data</span><span class="badge simulated">Simulated</span></p>
          <h1>MockErp</h1>
          <p>This service is an <strong>unaffiliated mock of an MI-style ERP interface</strong> behind an API gateway.
             It stands in for a system the Dealer Quote-to-Order POC does not own, exists only so the demo runs offline,
             and is labeled <em>Simulated</em> wherever it appears. Nothing here talks to a real system.</p>
          <h2>Endpoints in this milestone</h2>
          <table>
            <tr><th>Route</th><th>Purpose</th></tr>
            <tr><td><code>GET /health</code></td><td>Liveness for dev.sh and the ops console</td></tr>
            <tr><td><code>POST /oauth/token</code></td><td>OAuth 2.0 token endpoint: password and client-credentials grants</td></tr>
            <tr><td><code>GET /M3/m3api-rest/v2/execute/{program}/{transaction}</code></td><td>MI-style transaction call (bearer token); program <code>OIS100MI</code> for batch order entry</td></tr>
            <tr><td><code>GET /_orders</code></td><td>Inspection: batches and confirmed orders with their shipments (bearer token)</td></tr>
            <tr><td><code>POST /_events/ship/{orderNo}</code></td><td>Ship and invoice a confirmed order and post the <code>shipped</code> and <code>invoiced</code> events to the Api (bearer token)</td></tr>
            <tr><td><code>POST /_reset</code></td><td>Forget every batch, order and shipment; tokens stay valid (bearer token)</td></tr>
          </table>
          <p>Credentials are generated at startup by <code>dev.sh</code> and passed through the environment. None are stored in the repository.</p>
        </body>
        </html>
        """;

    /// <summary>Maps the landing route.</summary>
    public static IEndpointRouteBuilder MapLanding(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/", () => TypedResults.Content(Html, "text/html; charset=utf-8")).WithName("getLanding");
        return routes;
    }
}
