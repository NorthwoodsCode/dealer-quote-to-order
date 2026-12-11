namespace DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

/// <summary>Fails every request with a transport error while <see cref="ApiFactory.ErpDown"/> is on, and answers 401 to the next execute calls counted in <see cref="ApiFactory.RejectNextErpCalls"/>.</summary>
public sealed class ErpSwitchHandler(ApiFactory factory) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (factory.ErpDown)
        {
            throw new HttpRequestException("The ERP is switched off for this test.");
        }

        if (request.RequestUri?.AbsolutePath.StartsWith("/M3/", StringComparison.Ordinal) == true && factory.TakeRejection())
        {
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.Unauthorized) { RequestMessage = request });
        }

        return base.SendAsync(request, cancellationToken);
    }
}
