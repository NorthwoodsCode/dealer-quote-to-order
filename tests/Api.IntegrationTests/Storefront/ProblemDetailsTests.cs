using System.Net;
using System.Text.RegularExpressions;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Storefront;

public sealed partial class ProblemDetailsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task An_unknown_route_is_a_problem_document_with_a_w3c_trace_id()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(new Uri("/api/v1/does-not-exist", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        ProblemDocument problem = await response.ReadProblemAsync();
        TraceId().IsMatch(problem.TraceId).ShouldBeTrue($"trace id '{problem.TraceId}' is not 32 lowercase hex characters");
    }

    [Fact]
    public async Task The_trace_id_follows_the_incoming_traceparent_header()
    {
        using HttpClient client = factory.CreateClient();
        const string incomingTraceId = "4bf92f3577b34da6a3ce929d0e0e4736";
        client.DefaultRequestHeaders.Add("traceparent", $"00-{incomingTraceId}-00f067aa0ba902b7-01");

        using HttpResponseMessage response = await client.GetAsync(new Uri("/api/v1/sessions/current", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.ReadProblemAsync()).TraceId.ShouldBe(incomingTraceId);
    }

    [Fact]
    public async Task A_wrong_method_is_a_problem_document()
    {
        using HttpClient client = factory.CreateClient();
        await client.PrimeAntiForgeryAsync();

        using HttpResponseMessage response = await client.DeleteAsync(new Uri("/api/v1/settings", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.MethodNotAllowed);
        await response.ReadProblemAsync();
    }

    [GeneratedRegex("^[0-9a-f]{32}$")]
    private static partial Regex TraceId();
}
