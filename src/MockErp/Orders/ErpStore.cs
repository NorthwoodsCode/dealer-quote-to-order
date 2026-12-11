namespace DealerQuoteToOrder.MockErp.Orders;

/// <summary>Thread-safe in-memory batches and confirmed orders, with the two number sequences.</summary>
public sealed class ErpStore(TimeProvider clock)
{
    private const string DefaultWarehouse = "WI1";
    private const string ConfirmedStatus = "22";
    private const string ShippedStatus = "66";
    private const string DefaultCarrier = "DMFL";
    private const string DefaultCarrierName = "Demo Freight Lines";
    private const string DefaultCurrency = "USD";
    private const decimal DefaultPackWeightLbs = 25.0m;

    private readonly Lock gate = new();
    private readonly Dictionary<string, Batch> batches = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ConfirmedOrder> orders = new(StringComparer.Ordinal);
    private int batchSequence;
    private int orderSequence;
    private int invoiceSequence;

    private readonly HashSet<string> invoicePending = new(StringComparer.Ordinal);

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

    /// <summary>
    /// Marks a confirmed order shipped and invoiced, filling the defaults a request leaves out. For an order that already shipped
    /// but whose invoice event is still pending it returns the shipment again with <paramref name="invoiceOnly"/> set, so only that
    /// event is posted.
    /// </summary>
    public StoreFailure Ship(string orno, ShipRequest request, out ConfirmedOrder? shipped, out bool invoiceOnly)
    {
        lock (gate)
        {
            shipped = null;
            invoiceOnly = false;
            if (!orders.TryGetValue(orno, out ConfirmedOrder? order))
            {
                return StoreFailure.NotFound;
            }

            if (order.Shipment is not null)
            {
                if (!invoicePending.Contains(orno))
                {
                    return StoreFailure.AlreadyShipped;
                }

                shipped = order;
                invoiceOnly = true;
                return StoreFailure.None;
            }

            int packCount = request.PackCount ?? request.PackWeightsLbs?.Count ?? order.Lines.Count;
            IReadOnlyList<decimal> weights = request.PackWeightsLbs ?? [.. Enumerable.Repeat(DefaultPackWeightLbs, packCount)];
            string currency = batches.GetValueOrDefault(order.BatchOrno)?.Cucd ?? DefaultCurrency;
            Shipment shipment = new(
                clock.GetUtcNow(),
                request.Carrier ?? DefaultCarrier,
                request.CarrierName ?? DefaultCarrierName,
                request.BillOfLading ?? $"BOL{orno[2..]}",
                packCount,
                weights,
                $"IN{++invoiceSequence:D6}",
                order.Lines.Sum(LineAmount),
                currency);
            shipped = order with { Shipment = shipment, Orst = ShippedStatus };
            orders[orno] = shipped;
            return StoreFailure.None;
        }
    }

    /// <summary>Takes a shipment back after the Api did not accept its events; the invoice number is reused.</summary>
    public void Unship(string orno)
    {
        lock (gate)
        {
            if (orders.TryGetValue(orno, out ConfirmedOrder? order) && order.Shipment is not null)
            {
                orders[orno] = order with { Shipment = null, Orst = order.Orsl };
                invoicePending.Remove(orno);
                if (order.Shipment.InvoiceNumber == $"IN{invoiceSequence:D6}")
                {
                    invoiceSequence--;
                }
            }
        }
    }

    /// <summary>Remembers that the order's shipped event was accepted but its invoiced event was not, so the next ship call resends only that one.</summary>
    /// <param name="orno">The ERP order number.</param>
    public void MarkInvoicePending(string orno)
    {
        lock (gate)
        {
            invoicePending.Add(orno);
        }
    }

    /// <summary>Forgets a pending invoice event once it has been accepted.</summary>
    /// <param name="orno">The ERP order number.</param>
    public void ClearInvoicePending(string orno)
    {
        lock (gate)
        {
            invoicePending.Remove(orno);
        }
    }

    private static decimal LineAmount(BatchLine line) =>
        decimal.TryParse(line.Sapr, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out decimal price)
        && decimal.TryParse(line.Orqt, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out decimal qty)
            ? price * qty
            : 0m;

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
            invoiceSequence = 0;
            invoicePending.Clear();
        }
    }
}
