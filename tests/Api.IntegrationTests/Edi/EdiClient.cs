using System.Net;
using System.Net.Http.Json;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Edi;

/// <summary>Ops-console helpers for the EDI routes.</summary>
public static class EdiClient
{
    /// <summary>The inbox watcher tests wait up to this long for a file to be picked up and processed.</summary>
    public static readonly TimeSpan Patience = TimeSpan.FromSeconds(15);

    /// <summary>Reads every sample fixture.</summary>
    public static async Task<List<EdiFixtureDocument>> GetFixturesAsync(this HttpClient ops)
    {
        using HttpResponseMessage response = await ops.GetAsync(new Uri("/api/v1/edi/fixtures", UriKind.Relative), TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.ReadAsync<List<EdiFixtureDocument>>();
    }

    /// <summary>Runs the playground and checks it answered 200.</summary>
    public static async Task<EdiPlaygroundDocument> PlaygroundAsync(this HttpClient ops, string partnerId, string content)
    {
        using HttpResponseMessage response = await ops.PostAsJsonAsync(new Uri("/api/v1/edi/playground", UriKind.Relative), new { partnerId, content }, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.ReadAsync<EdiPlaygroundDocument>();
    }

    /// <summary>Drops a fixture into a partner's inbox and returns the file name.</summary>
    public static async Task<string> DropFixtureAsync(this HttpClient ops, string partnerId, string fixture, string? fileName = null)
    {
        using HttpResponseMessage response = await ops.PostAsJsonAsync(new Uri($"/api/v1/ops/edi/inbox/{partnerId}", UriKind.Relative), new { fixture, fileName }, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        return (await response.ReadAsync<EdiInboxDroppedDocument>()).FileName;
    }

    /// <summary>Drops raw text into a partner's inbox and returns the file name.</summary>
    public static async Task<string> DropContentAsync(this HttpClient ops, string partnerId, string content, string? fileName = null)
    {
        using HttpResponseMessage response = await ops.PostAsJsonAsync(new Uri($"/api/v1/ops/edi/inbox/{partnerId}", UriKind.Relative), new { content, fileName }, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        return (await response.ReadAsync<EdiInboxDroppedDocument>()).FileName;
    }

    /// <summary>Lists documents, newest first, with an optional query string such as <c>?type=850</c>.</summary>
    public static async Task<List<EdiDocumentSummaryDocument>> ListDocumentsAsync(this HttpClient ops, string query = "")
    {
        using HttpResponseMessage response = await ops.GetAsync(new Uri("/api/v1/ops/edi/documents" + query, UriKind.Relative), TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.ReadAsync<List<EdiDocumentSummaryDocument>>();
    }

    /// <summary>Reads one document in full.</summary>
    public static async Task<EdiDocumentDetailDocument> GetDocumentAsync(this HttpClient ops, int id)
    {
        using HttpResponseMessage response = await ops.GetAsync(new Uri($"/api/v1/ops/edi/documents/{id}", UriKind.Relative), TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.ReadAsync<EdiDocumentDetailDocument>();
    }

    /// <summary>Waits until the 850 that came from a file has a final status (anything but Received) and returns it.</summary>
    public static async Task<EdiDocumentSummaryDocument> WaitForInboundAsync(this HttpClient ops, string fileName)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow + Patience;
        while (DateTimeOffset.UtcNow < deadline)
        {
            List<EdiDocumentSummaryDocument> found = await ops.ListDocumentsAsync("?direction=inbound&limit=500");
            EdiDocumentSummaryDocument? match = found.FirstOrDefault(document => document.FileName == fileName && document.Status != "Received");
            if (match is not null)
            {
                return match;
            }

            await Task.Delay(25, TestContext.Current.CancellationToken);
        }

        throw new ShouldAssertException($"No finished inbound document for {fileName} appeared in time.");
    }

    /// <summary>The documents related to an inbound one, as its detail lists them.</summary>
    public static async Task<List<EdiDocumentSummaryDocument>> RelatedAsync(this HttpClient ops, int inboundId) =>
        (await ops.GetDocumentAsync(inboundId)).Related;
}
