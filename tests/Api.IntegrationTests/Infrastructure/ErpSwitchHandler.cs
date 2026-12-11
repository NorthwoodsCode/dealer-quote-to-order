namespace DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

/// <summary>Fails every request with a transport error while <see cref="ApiFactory.ErpDown"/> is on, and answers 401 to the next execute calls counted in <see cref="ApiFactory.RejectNextErpCalls"/> and a business-error envelope to those counted in <see cref="ApiFactory.RejectNextErpCallsWithBusinessError"/>. It also logs every M3 request path.</summary>
public sealed class ErpSwitchHandler(ApiFactory factory) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        bool execute = request.RequestUri?.AbsolutePath.StartsWith("/M3/", StringComparison.Ordinal) == true;
        if (execute)
        {
            factory.ErpRequests.Enqueue(request.RequestUri!.AbsolutePath);
        }

        if (factory.ErpDown)
        {
            throw new HttpRequestException("The ERP is switched off for this test.");
        }

        int call = execute ? factory.NextErpCall() : 0;
        if (execute && factory.CancelOnNextErpCall is { } stopping)
        {
            factory.CancelOnNextErpCall = null;
            await stopping.CancelAsync();
        }

        if (execute && factory.FailAfterErpCalls is { } limit && call > limit)
        {
            throw new HttpRequestException("The ERP is cut off for this test.");
        }

        if (request.RequestUri?.AbsolutePath.StartsWith("/M3/", StringComparison.Ordinal) == true && factory.TakeRejection())
        {
            return new HttpResponseMessage(System.Net.HttpStatusCode.Unauthorized) { RequestMessage = request };
        }

        if (request.RequestUri?.AbsolutePath.StartsWith("/M3/", StringComparison.Ordinal) == true && factory.TakeBusinessRejection())
        {
            const string Envelope = """{"nrOfFailedTransactions":1,"results":[{"transaction":"x","records":[],"errorCode":"UNKNOWN_ITEM","errorMessage":"Item is not known to the ERP.","errorField":"ITNO"}]}""";
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                RequestMessage = request,
                Content = new StringContent(Envelope, System.Text.Encoding.UTF8, "application/json"),
            };
        }

        HttpResponseMessage response = await base.SendAsync(request, cancellationToken);
        if (execute && factory.LoseResponseOfErpCall == call)
        {
            response.Dispose();
            throw new HttpRequestException("The response was lost after the ERP processed the call.");
        }

        return response;
    }
}
