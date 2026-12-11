namespace DealerQuoteToOrder.Api.Edi;

/// <summary>Takes one inbound interchange from file to order; the inbox watcher and the certification run call it.</summary>
public interface IEdiInboundProcessor
{
    /// <summary>Processes one file. A format problem is recorded as a rejected document; any other failure propagates.</summary>
    /// <param name="partnerId">The partner whose inbox the file came from.</param>
    /// <param name="fileName">The file name.</param>
    /// <param name="content">The X12 text.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    public Task<EdiProcessingResult> ProcessAsync(string partnerId, string fileName, string content, CancellationToken cancellationToken);
}
