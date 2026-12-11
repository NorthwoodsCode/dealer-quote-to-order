namespace DealerQuoteToOrder.Api.Erp;

/// <summary>
/// The only seam that speaks the ERP wire format. Business errors raise <see cref="ErpBusinessException"/>;
/// anything that means "the ERP did not answer" raises <see cref="ErpUnavailableException"/>.
/// </summary>
public interface IErpClient
{
    /// <summary>Prices one line for a customer.</summary>
    public Task<ErpPrice> GetPriceAsync(string customerId, string productId, string uom, int qty, CancellationToken cancellationToken);

    /// <summary>Lists the quantity breaks a customer qualifies for, ascending, in the requested unit.</summary>
    public Task<IReadOnlyList<ErpPriceBreak>> ListPriceBreaksAsync(string customerId, string productId, string uom, CancellationToken cancellationToken);

    /// <summary>Reads availability per warehouse; a made-to-order product has none.</summary>
    public Task<IReadOnlyList<ErpStock>> GetAvailabilityAsync(string productId, CancellationToken cancellationToken);

    /// <summary>Creates a batch order head and returns the batch number.</summary>
    public Task<string> AddBatchHeadAsync(ErpBatchHead head, CancellationToken cancellationToken);

    /// <summary>Adds a line to an open batch and returns the ERP line number.</summary>
    public Task<string> AddBatchLineAsync(string batchNumber, ErpBatchLine line, CancellationToken cancellationToken);

    /// <summary>Confirms a batch and returns the customer order number.</summary>
    public Task<string> ConfirmAsync(string batchNumber, CancellationToken cancellationToken);

    /// <summary>Reads a confirmed order head.</summary>
    public Task<ErpHead> GetHeadAsync(string orderNumber, CancellationToken cancellationToken);

    /// <summary>Clears the ERP mock's batches and orders.</summary>
    public Task ResetAsync(CancellationToken cancellationToken);
}
