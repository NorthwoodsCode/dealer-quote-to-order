namespace DealerQuoteToOrder.MockErp.Orders;

/// <summary>Thread-safe in-memory batches and confirmed orders, with the two number sequences.</summary>
public sealed class ErpStore(TimeProvider clock)
{
    private const string DefaultWarehouse = "WI1";
    private const string ConfirmedStatus = "22";

    private readonly Lock gate = new();
    private readonly Dictionary<string, Batch> batches = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ConfirmedOrder> orders = new(StringComparer.Ordinal);
    private int batchSequence;
    private int orderSequence;

    /// <summary>Creates a new open batch every time and returns its number.</summary>
    public string AddBatch(string cuno, BatchHeadOptions options)
    {
        lock (gate)
        {
            string orno = $"B{++batchSequence:D6}";
            batches[orno] = new Batch(
                orno,
                BatchStatus.Open,
                cuno,
                options.Cuor,
                options.Oref,
                options.Yref,
                options.Nref,
                options.Adid,
                options.Whlo,
                options.Rldt,
                options.Ortp,
                options.Cucd,
                null,
                [],
                clock.GetUtcNow());
            return orno;
        }
    }

    /// <summary>Appends a line to an open batch and returns its line number.</summary>
    public StoreFailure AddLine(string orno, BatchLineInput input, out string ponr)
    {
        lock (gate)
        {
            ponr = string.Empty;
            if (!batches.TryGetValue(orno, out Batch? batch))
            {
                return StoreFailure.NotFound;
            }

            if (batch.Status == BatchStatus.Confirmed)
            {
                return StoreFailure.AlreadyConfirmed;
            }

            ponr = (batch.Lines.Count + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            BatchLine line = new(
                ponr,
                input.Itno,
                input.Itds,
                input.Orqt ?? "1",
                input.Alun ?? "EA",
                input.Sapr ?? "0",
                input.Whlo ?? batch.Whlo ?? DefaultWarehouse,
                input.Dwdt,
                input.Cuor);
            batches[orno] = batch with { Lines = [.. batch.Lines, line] };
            return StoreFailure.None;
        }
    }

    /// <summary>Confirms an open, non-empty batch into a new customer order.</summary>
    public StoreFailure Confirm(string orno, out ConfirmedOrder? order)
    {
        lock (gate)
        {
            order = null;
            if (!batches.TryGetValue(orno, out Batch? batch))
            {
                return StoreFailure.NotFound;
            }

            if (batch.Status == BatchStatus.Confirmed)
            {
                return StoreFailure.AlreadyConfirmed;
            }

            if (batch.Lines.Count == 0)
            {
                return StoreFailure.EmptyBatch;
            }

            order = new ConfirmedOrder(
                $"CO{++orderSequence:D6}",
                batch.Orno,
                batch.Cuno,
                batch.Cuor,
                batch.Oref,
                batch.Yref,
                ConfirmedStatus,
                ConfirmedStatus,
                batch.Lines,
                clock.GetUtcNow());
            orders[order.Orno] = order;
            batches[orno] = batch with { Status = BatchStatus.Confirmed, ConfirmedOrno = order.Orno };
            return StoreFailure.None;
        }
    }

    /// <summary>Finds a batch by its number.</summary>
    public Batch? FindBatch(string orno)
    {
        lock (gate)
        {
            return batches.GetValueOrDefault(orno);
        }
    }

    /// <summary>Lists the batches whose customer order number equals the reference, newest first.</summary>
    public IReadOnlyList<Batch> FindBatchesByReference(string cuor)
    {
        lock (gate)
        {
            return [.. batches.Values.Where(batch => string.Equals(batch.Cuor, cuor, StringComparison.Ordinal)).OrderByDescending(batch => batch.Orno, StringComparer.Ordinal)];
        }
    }

    /// <summary>Finds a customer order by its number.</summary>
    public ConfirmedOrder? FindOrder(string orno)
    {
        lock (gate)
        {
            return orders.GetValueOrDefault(orno);
        }
    }

    /// <summary>Copies everything the store holds, in creation order.</summary>
    public OrdersSnapshot Snapshot()
    {
        lock (gate)
        {
            return new OrdersSnapshot(
                [.. batches.Values.OrderBy(batch => batch.Orno, StringComparer.Ordinal)],
                [.. orders.Values.OrderBy(order => order.Orno, StringComparer.Ordinal)]);
        }
    }

    /// <summary>Forgets every batch and order and restarts both sequences.</summary>
    public void Reset()
    {
        lock (gate)
        {
            batches.Clear();
            orders.Clear();
            batchSequence = 0;
            orderSequence = 0;
        }
    }
}
