using System.Net;
using System.Net.Http.Json;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Ops;

public sealed class OpsAuthorizationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly (HttpMethod Method, string Path, object? Body)[] Routes =
    [
        (HttpMethod.Post, "/api/v1/ops/reset", null),
        (HttpMethod.Get, "/api/v1/ops/integration-log", null),
        (HttpMethod.Get, "/api/v1/ops/outbox", null),
        (HttpMethod.Post, "/api/v1/ops/outbox/1/retry", null),
        (HttpMethod.Get, "/api/v1/ops/chaos", null),
        (HttpMethod.Put, "/api/v1/ops/chaos", new { latencyMs = 0 }),
        (HttpMethod.Get, "/api/v1/ops/demo-mode", null),
        (HttpMethod.Put, "/api/v1/ops/demo-mode", new { naiveRetry = false }),
        (HttpMethod.Get, "/api/v1/ops/erp-orders", null),
    ];

    private static HttpRequestMessage Request((HttpMethod Method, string Path, object? Body) route) =>
        new(route.Method, new Uri(route.Path, UriKind.Relative)) { Content = route.Body is null ? null : JsonContent.Create(route.Body) };

    [Fact]
    public async Task A_buyer_gets_403_on_every_ops_route()
    {
        using HttpClient buyer = await factory.SignedInAsync("buyer@hometown.demo");

        foreach ((HttpMethod Method, string Path, object? Body) route in Routes)
        {
            using HttpRequestMessage request = Request(route);
            using HttpResponseMessage response = await buyer.SendAsync(request, Ct);

            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, $"{route.Method} {route.Path}");
            await response.ReadProblemAsync();
        }
    }

    [Fact]
    public async Task A_signed_out_caller_gets_401_on_every_ops_route()
    {
        using HttpClient anonymous = factory.CreateClient();
        await anonymous.PrimeAntiForgeryAsync();

        foreach ((HttpMethod Method, string Path, object? Body) route in Routes)
        {
            using HttpRequestMessage request = Request(route);
            using HttpResponseMessage response = await anonymous.SendAsync(request, Ct);

            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, $"{route.Method} {route.Path}");
        }
    }

    [Fact]
    public async Task The_admin_token_reaches_the_read_only_ops_routes()
    {
        using HttpClient admin = factory.CreateClient();
        admin.UseBearer(ApiFactory.AdminToken);

        using HttpResponseMessage log = await admin.GetAsync(new Uri("/api/v1/ops/integration-log?limit=1", UriKind.Relative), Ct);
        using HttpResponseMessage outbox = await admin.GetAsync(new Uri("/api/v1/ops/outbox?limit=1", UriKind.Relative), Ct);

        log.StatusCode.ShouldBe(HttpStatusCode.OK);
        outbox.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
