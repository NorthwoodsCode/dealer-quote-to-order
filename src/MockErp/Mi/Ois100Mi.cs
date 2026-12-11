using System.Globalization;
using DealerQuoteToOrder.MockErp.Orders;

namespace DealerQuoteToOrder.MockErp.Mi;

/// <summary>Program <c>OIS100MI</c>: batch order entry and read-back over the in-memory <see cref="ErpStore"/>.</summary>
public sealed class Ois100Mi(ErpStore store) : IMiProgram
{
    private const string OpenStatus = "05";
    private const string ConfirmedStatus = "22";

    private static readonly HashSet<string> KnownCustomers = new(["HOMETOWN", "LAKESIDE", "BIGBOX"], StringComparer.Ordinal);

    /// <inheritdoc />
    public string Name => "OIS100MI";

    /// <inheritdoc />
    public MiTransaction? Find(string transaction) => transaction switch
    {
        "AddBatchHead" => AddBatchHead,
        "AddBatchLine" => AddBatchLine,
        "Confirm" => Confirm,
        "GetBatchHead" => GetBatchHead,
        "GetHead" => GetHead,
        "GetLine" => GetLine,
        "LstBatchLine" => LstBatchLine,
        "MockLstBatchHeadByRef" => MockLstBatchHeadByRef,
        _ => null,
    };

    private static MiResult Missing(string field) =>
        MiResult.Fail("MISSING_FIELD", $"Field {field} is mandatory.", field);

    private static MiResult NotFound(string field, string value) =>
        MiResult.Fail("NOT_FOUND", $"No record found for {field} {value}.", field);

    private static MiResult Failure(StoreFailure failure, string orno) => failure switch
    {
        StoreFailure.AlreadyConfirmed => MiResult.Fail("ALREADY_CONFIRMED", $"Batch {orno} is already confirmed.", "ORNO"),
        StoreFailure.EmptyBatch => MiResult.Fail("EMPTY_BATCH", $"Batch {orno} has no lines.", "ORNO"),
        _ => NotFound("ORNO", orno),
    };

    private static Dictionary<string, string> LineRecord(string orno, BatchLine line)
    {
        Dictionary<string, string> record = new(StringComparer.Ordinal)
        {
            ["ORNO"] = orno,
            ["PONR"] = line.Ponr,
            ["ITNO"] = line.Itno,
            ["ITDS"] = line.Itds ?? string.Empty,
            ["ORQT"] = line.Orqt,
            ["ALUN"] = line.Alun,
            ["SAPR"] = line.Sapr,
            ["WHLO"] = line.Whlo,
            ["DWDT"] = line.Dwdt ?? string.Empty,
            ["CUOR"] = line.Cuor ?? string.Empty,
        };
        return record;
    }

    private MiResult AddBatchHead(MiInput input)
    {
        string? cuno = input.Get("CUNO");
        if (cuno is null)
        {
            return Missing("CUNO");
        }

        if (!KnownCustomers.Contains(cuno))
        {
            return MiResult.Fail("UNKNOWN_CUSTOMER", $"Customer {cuno} does not exist.", "CUNO");
        }

        BatchHeadOptions options = new(
            input.Get("ORTP"),
            input.Get("RLDT"),
            input.Get("CUOR"),
            input.Get("OREF"),
            input.Get("YREF"),
            input.Get("NREF"),
            input.Get("ADID"),
            input.Get("WHLO"),
            input.Get("CUCD"));
        return MiResult.Ok(new Dictionary<string, string> { ["ORNO"] = store.AddBatch(cuno, options) });
    }

    private MiResult AddBatchLine(MiInput input)
    {
        string? orno = input.Get("ORNO");
        if (orno is null)
        {
            return Missing("ORNO");
        }

        string? itno = input.Get("ITNO");
        if (itno is null)
        {
            return Missing("ITNO");
        }

        string? orqt = input.Get("ORQT");
        if (orqt is not null && !(int.TryParse(orqt, NumberStyles.None, CultureInfo.InvariantCulture, out int quantity) && quantity is >= 1 and <= 99999))
        {
            return MiResult.Fail("MISSING_FIELD", "ORQT must be a whole number from 1 to 99999.", "ORQT");
        }

        string? sapr = input.Get("SAPR");
        if (sapr is not null && !(decimal.TryParse(sapr, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal salesPrice) && salesPrice >= 0m))
        {
            return MiResult.Fail("MISSING_FIELD", "SAPR must be a non-negative decimal number.", "SAPR");
        }

        BatchLineInput line = new(itno, orqt, input.Get("ALUN"), sapr, input.Get("WHLO"), input.Get("DWDT"), input.Get("ITDS"), input.Get("CUOR"));
        StoreFailure failure = store.AddLine(orno, line, out string ponr);
        return failure == StoreFailure.None
            ? MiResult.Ok(new Dictionary<string, string> { ["ORNO"] = orno, ["PONR"] = ponr })
            : Failure(failure, orno);
    }

    private MiResult Confirm(MiInput input)
    {
        string? orno = input.Get("ORNO");
        if (orno is null)
        {
            return Missing("ORNO");
        }

        StoreFailure failure = store.Confirm(orno, out ConfirmedOrder? order);
        return failure == StoreFailure.None && order is not null
            ? MiResult.Ok(new Dictionary<string, string> { ["ORNO"] = order.Orno, ["MockBatchOrno"] = order.BatchOrno })
            : Failure(failure, orno);
    }

    private MiResult GetBatchHead(MiInput input)
    {
        string? orno = input.Get("ORNO");
        if (orno is null)
        {
            return Missing("ORNO");
        }

        Batch? batch = store.FindBatch(orno);
        if (batch is null)
        {
            return NotFound("ORNO", orno);
        }

        string status = batch.Status == BatchStatus.Confirmed ? ConfirmedStatus : OpenStatus;
        return MiResult.Ok(new Dictionary<string, string>
        {
            ["ORNO"] = batch.Orno,
            ["ORST"] = status,
            ["ORSL"] = status,
            ["CUNO"] = batch.Cuno,
            ["CUOR"] = batch.Cuor ?? string.Empty,
            ["OREF"] = batch.Oref ?? string.Empty,
            ["YREF"] = batch.Yref ?? string.Empty,
            ["MockConfirmedOrno"] = batch.ConfirmedOrno ?? string.Empty,
        });
    }

    private MiResult GetHead(MiInput input)
    {
        string? orno = input.Get("ORNO");
        if (orno is null)
        {
            return Missing("ORNO");
        }

        ConfirmedOrder? order = store.FindOrder(orno);
        if (order is null)
        {
            return NotFound("ORNO", orno);
        }

        return MiResult.Ok(new Dictionary<string, string>
        {
            ["ORNO"] = order.Orno,
            ["CUNO"] = order.Cuno,
            ["CUOR"] = order.Cuor ?? string.Empty,
            ["OREF"] = order.Oref ?? string.Empty,
            ["YREF"] = order.Yref ?? string.Empty,
            ["ORST"] = order.Orst,
            ["ORSL"] = order.Orsl,
            ["MockBatchOrno"] = order.BatchOrno,
        });
    }

    private MiResult GetLine(MiInput input)
    {
        string? orno = input.Get("ORNO");
        if (orno is null)
        {
            return Missing("ORNO");
        }

        string? ponr = input.Get("PONR");
        if (ponr is null)
        {
            return Missing("PONR");
        }

        ConfirmedOrder? order = store.FindOrder(orno);
        if (order is null)
        {
            return NotFound("ORNO", orno);
        }

        BatchLine? line = order.Lines.FirstOrDefault(candidate => candidate.Ponr == ponr);
        return line is null ? NotFound("PONR", ponr) : MiResult.Ok(LineRecord(order.Orno, line));
    }

    private MiResult LstBatchLine(MiInput input)
    {
        string? orno = input.Get("ORNO");
        if (orno is null)
        {
            return Missing("ORNO");
        }

        Batch? batch = store.FindBatch(orno);
        return batch is null
            ? NotFound("ORNO", orno)
            : MiResult.Ok(batch.Lines.Select(line => (IReadOnlyDictionary<string, string>)LineRecord(batch.Orno, line)));
    }

    private MiResult MockLstBatchHeadByRef(MiInput input)
    {
        string? cuor = input.Get("CUOR");
        if (cuor is null)
        {
            return Missing("CUOR");
        }

        return MiResult.Ok(store.FindBatchesByReference(cuor).Select(batch => (IReadOnlyDictionary<string, string>)new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["ORNO"] = batch.Orno,
            ["ORST"] = batch.Status == BatchStatus.Confirmed ? ConfirmedStatus : OpenStatus,
            ["CUNO"] = batch.Cuno,
            ["CUOR"] = batch.Cuor ?? string.Empty,
            ["YREF"] = batch.Yref ?? string.Empty,
            ["MockConfirmedOrno"] = batch.ConfirmedOrno ?? string.Empty,
        }));
    }
}
