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

    /// <summary>Reads how far a batch got: its status and, once confirmed, the customer order number.</summary>
    public Task<ErpBatchStatus> GetBatchHeadAsync(string batchNumber, CancellationToken cancellationToken);

    /// <summary>Lists the batch heads that carry the storefront's order reference, newest first.</summary>
    public Task<IReadOnlyList<ErpBatchStatus>> ListBatchHeadsByReferenceAsync(string reference, CancellationToken cancellationToken);

    /// <summary>Lists the lines a batch already holds, with the references the storefront sent.</summary>
    public Task<IReadOnlyList<ErpBatchLineRef>> ListBatchLinesAsync(string batchNumber, CancellationToken cancellationToken);

    /// <summary>Reads the ERP mock's fault injection.</summary>
    public Task<ChaosSettings> GetChaosAsync(CancellationToken cancellationToken);

    /// <summary>Changes the ERP mock's fault injection; omitted members keep their value. Returns the settings after the change.</summary>
    public Task<ChaosSettings> SetChaosAsync(ChaosSettings change, CancellationToken cancellationToken);

    /// <summary>Reads everything the ERP mock holds, batch heads and confirmed orders separately.</summary>
    public Task<ErpOrdersSnapshot> GetOrdersSnapshotAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Asks the ERP mock to ship and invoice a confirmed order; it posts the ship and invoice events to the Api before it answers.
    /// A missing order raises <see cref="ErpBusinessException"/> with code <c>NOT_FOUND</c>, a shipped one with <c>ALREADY_SHIPPED</c>.
    /// </summary>
    public Task<ErpShipOutcome> ShipOrderAsync(string orderNumber, ErpShipRequest request, CancellationToken cancellationToken);

    /// <summary>Clears the ERP mock's batches, orders and chaos settings.</summary>
    public Task ResetAsync(CancellationToken cancellationToken);
}
