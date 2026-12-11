using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using DealerQuoteToOrder.Api.Carts;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Api.Erp;
using DealerQuoteToOrder.Domain.Carts;
using DealerQuoteToOrder.Domain.Handlers;
using DealerQuoteToOrder.Domain.Orders;
using DealerQuoteToOrder.Edi.Acknowledgments;
using DealerQuoteToOrder.Edi.Documents;
using DealerQuoteToOrder.Edi.Envelope;
using DealerQuoteToOrder.Edi.Mapping;
using DealerQuoteToOrder.Edi.Partners;
using DealerQuoteToOrder.Edi.Pipeline;
using DealerQuoteToOrder.Edi.Playground;
using DealerQuoteToOrder.Edi.X12;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace DealerQuoteToOrder.Api.Edi;

/// <summary>
/// Takes one inbound interchange from file to order: reads and checks it, stores the 850, answers with a 997, maps the purchase order,
/// refuses a duplicate PO, runs the one order chain for the accepted lines, then answers with an 855 and records the price variances.
/// Only the pure steps come from the Edi library; everything with history or side effects is here.
/// </summary>
public sealed class EdiInboundProcessor(
    AppDbContext db,
    PartnerDirectory partners,
    CartRepository carts,
    IEnumerable<IHandler<SubmitOrderParameter, SubmitOrderResult>> handlers,
    EdiControlNumberService numbers,
    EdiDocumentStore store,
    TimeProvider clock) : IEdiInboundProcessor
{
    private const int MaxPoLength = 20;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <inheritdoc />
    public async Task<EdiProcessingResult> ProcessAsync(string partnerId, string fileName, string content, CancellationToken cancellationToken)
    {
        PartnerRuntime partner = partners.Find(partnerId) ?? throw new ArgumentException($"No partner '{partnerId}'.", nameof(partnerId));
        using Activity activity = new Activity("edi.inbound").Start();
        string traceId = activity.TraceId.ToString();
        DateTimeOffset now = clock.GetUtcNow();

        IReadOnlyList<Segment> segments;
        try
        {
            segments = SegmentReader.Read(content);
        }
        catch (EdiFormatException exception)
        {
            return await RecordUnreadableAsync(partner, fileName, content, exception.Message, now, traceId, cancellationToken);
        }

        InboundResult read = EdiInboundPipeline.RunSegments(segments, partner.Profile, partner.Items, partner.Prices, partner.ShipToByLocationCode, partner.DefaultShipToId, ControlNumbers.First, now);
        EdiPlaygroundResult shown = read.ToPlaygroundResult();
        EdiDocumentEntity inbound = await StoreInboundAsync(partner, fileName, content, read, shown, now, traceId, cancellationToken);
        if (read.Document is null || read.Mapping is null)
        {
            return new EdiProcessingResult(inbound.Id, inbound.Status, null, 0, read.Envelope, null, null, []);
        }

        Decision decision = await DecideAsync(partner, read.Document, read.Mapping, inbound, fileName, read.Envelope!.InterchangeControlNumber, cancellationToken);
        try
        {
            return await FinishAsync(partner, read, inbound.Id, decision, now, traceId, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await RecordInterruptedAsync(partner, inbound.Id, decision, exception.Message, cancellationToken);
            throw;
        }
    }

    /// <summary>
    /// The order chain commits on its own, so a failure while the acknowledgment and the variances were being written would leave
    /// an order without a partner and an 850 stuck at <c>Received</c>. This marks the 850 <c>Failed</c>, links the order when one was
    /// created and tags it with the partner, so a resend is a duplicate and a later ship event still finds its partner.
    /// </summary>
    private async Task RecordInterruptedAsync(PartnerRuntime partner, int inboundId, Decision decision, string error, CancellationToken cancellationToken)
    {
        db.ChangeTracker.Clear();
        string summary = Truncate(decision.OrderId is null ? error : $"Order {decision.WebOrderNumber} was created but the acknowledgment failed: {error}");
        string errors = JsonSerializer.Serialize(new[] { error }, Json);
        await db.EdiDocuments.Where(document => document.Id == inboundId).ExecuteUpdateAsync(
            set => set
                .SetProperty(document => document.Status, EdiDocumentStatuses.Failed)
                .SetProperty(document => document.OrderId, decision.OrderId)
                .SetProperty(document => document.Summary, summary)
                .SetProperty(document => document.ErrorsJson, errors),
            cancellationToken);
        if (decision.OrderId is { } orderId)
        {
            string partnerId = partner.Profile.Id;
            await db.Orders.Where(order => order.Id == orderId).ExecuteUpdateAsync(set => set.SetProperty(order => order.PartnerId, partnerId), cancellationToken);
        }
    }

    private async Task<EdiProcessingResult> RecordUnreadableAsync(
        PartnerRuntime partner,
        string fileName,
        string content,
        string reason,
        DateTimeOffset now,
        string traceId,
        CancellationToken cancellationToken)
    {
        EdiPlaygroundResult shown = new InboundResult(partner.Profile.Id, [], null, null, null, null, null, reason).ToPlaygroundResult();
        EdiDocumentEntity entity = new()
        {
            PartnerId = partner.Profile.Id,
            Direction = EdiDocumentEntity.Inbound,
            Type = EdiDocumentTypes.Unknown,
            Status = EdiDocumentStatuses.Rejected,
            FileName = fileName,
            At = now,
            Summary = Truncate($"Could not be read: {reason}"),
            Raw = content,
            SegmentsJson = "[]",
            EnvelopeJson = JsonSerializer.Serialize(shown.Envelope, Json),
            ErrorsJson = JsonSerializer.Serialize(new[] { reason }, Json),
            TraceId = traceId,
        };
        db.EdiDocuments.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return new EdiProcessingResult(entity.Id, entity.Status, null, 0, null, null, null, [reason]);
    }

    private async Task<EdiDocumentEntity> StoreInboundAsync(
        PartnerRuntime partner,
        string fileName,
        string content,
        InboundResult read,
        EdiPlaygroundResult shown,
        DateTimeOffset now,
        string traceId,
        CancellationToken cancellationToken)
    {
        EnvelopeValidation envelope = read.Envelope!;
        string? firstSet = envelope.Sets.Select(set => set.Set.Id).FirstOrDefault();
        EdiDocumentEntity entity = new()
        {
            PartnerId = partner.Profile.Id,
            Direction = EdiDocumentEntity.Inbound,
            Type = firstSet is not null && EdiDocumentTypes.All.Contains(firstSet) ? firstSet : EdiDocumentTypes.Unknown,
            Status = read.Document is null ? EdiDocumentStatuses.Rejected : EdiDocumentStatuses.Received,
            FileName = fileName,
            At = now,
            InterchangeControlNumber = NullIfEmpty(envelope.InterchangeControlNumber),
            GroupControlNumber = NullIfEmpty(envelope.GroupControlNumber),
            TransactionControlNumber = NullIfEmpty(envelope.TransactionControlNumber),
            PoNumber = read.Document?.PoNumber,
            Summary = read.Document is null ? Truncate(EnvelopeSummary(envelope)) : null,
            Raw = content,
            SegmentsJson = JsonSerializer.Serialize(shown.Segments, Json),
            EnvelopeJson = JsonSerializer.Serialize(shown.Envelope, Json),
            DocumentJson = shown.Document is null ? null : JsonSerializer.Serialize(shown.Document, Json),
            TraceId = traceId,
        };

        List<EdiDocumentEntity> written = [];
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.EdiDocuments.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        if (partner.Profile.Acknowledgments.Send997 && read.Ack997 is not null)
        {
            ControlNumbers control = await numbers.AllocateAsync(partner.Profile.Id, cancellationToken);
            string text = Ack997Writer.Write(envelope, partner.Profile, control, now);
            written.Add(await store.AddOutboundAsync(
                new EdiDocumentStore.OutboundDocument(partner.Profile.Id, EdiDocumentTypes.FunctionalAck, text, control, now, entity.PoNumber, null, entity.Id, $"997 {envelope.Status.ToCode()}", false, traceId),
                cancellationToken));
        }

        await transaction.CommitAsync(cancellationToken);
        foreach (EdiDocumentEntity document in written)
        {
            await store.WriteOutboxFileAsync(document, cancellationToken);
        }

        return entity;
    }

    private async Task<Decision> DecideAsync(
        PartnerRuntime partner,
        PurchaseOrder850 order,
        MappedPurchaseOrder mapping,
        EdiDocumentEntity inbound,
        string fileName,
        string isa13,
        CancellationToken cancellationToken)
    {
        PartnerProfile profile = partner.Profile;
        if (await IsDuplicateAsync(profile, order.PoNumber, inbound.Id, cancellationToken))
        {
            return Decision.Ack(EdiDocumentStatuses.Duplicate, PurchaseOrderMapper.RejectAll(order, profile, "duplicate PO", mapping.ShipToId, mapping.ShipToError), [], false);
        }

        if (mapping.Hold)
        {
            return Decision.Quiet(EdiDocumentStatuses.Held, mapping);
        }

        if (order.PoNumber.Length > MaxPoLength)
        {
            string reason = $"The PO number has more than {MaxPoLength} characters.";
            return Decision.Ack(EdiDocumentStatuses.Failed, PurchaseOrderMapper.RejectAll(order, profile, reason, mapping.ShipToId), [reason], false);
        }

        if (mapping.ShipToError is not null)
        {
            return Decision.Ack(EdiDocumentStatuses.Failed, mapping, [mapping.ShipToError], false);
        }

        if (!mapping.OrderLines.Any())
        {
            return Decision.Ack(EdiDocumentStatuses.Rejected, mapping, [], mapping.Variances.Count > 0);
        }

        return await RunChainAsync(partner, order, mapping, fileName, isa13, cancellationToken);
    }

    private async Task<bool> IsDuplicateAsync(PartnerProfile profile, string poNumber, int self, CancellationToken cancellationToken) =>
        await db.EdiDocuments.AsNoTracking().AnyAsync(
            document => document.PartnerId == profile.Id
                && document.Direction == EdiDocumentEntity.Inbound
                && document.Type == EdiDocumentTypes.PurchaseOrder
                && document.PoNumber == poNumber
                && document.Id != self
                && (document.Status == EdiDocumentStatuses.Ordered || document.Status == EdiDocumentStatuses.Held || document.OrderId != null),
            cancellationToken)
        || await db.Orders.AsNoTracking().AnyAsync(
            order => order.CustomerId == profile.CustomerId && order.PoNumber == poNumber && order.Source == OrderSource.Edi,
            cancellationToken);

    private async Task<Decision> RunChainAsync(
        PartnerRuntime partner,
        PurchaseOrder850 order,
        MappedPurchaseOrder mapping,
        string fileName,
        string isa13,
        CancellationToken cancellationToken)
    {
        PartnerProfile profile = partner.Profile;
        string shipToId = mapping.ShipToId!;
        CartEntity entity = await carts.GetOrCreateAsync(profile.CustomerId, cancellationToken);
        Cart cart = new(entity.Id, profile.CustomerId, shipToId, []);
        foreach (MappedLine line in mapping.OrderLines)
        {
            cart = cart.Add(new CartLine(Guid.NewGuid(), line.ProductId!, line.Uom!, line.Qty, null));
        }

        entity.ShipToId = shipToId;
        await carts.SaveAsync(entity, cart, cancellationToken);
        SubmitOrderParameter parameter = new(
            CartRepository.ToDomain(entity),
            OrderSource.Edi,
            $"edi:{profile.Id}:{order.PoNumber}:{isa13}",
            order.PoNumber,
            null,
            $"EDI 850 from {profile.Id}, file {fileName}",
            profile.CustomerId,
            shipToId,
            $"edi@{profile.Id.ToLowerInvariant()}.partner");

        try
        {
            SubmitOrderResult result = await HandlerChainBuilder.Build(handlers).ExecuteAsync(parameter, new SubmitOrderResult(), cancellationToken);
            if (result.Failed)
            {
                return Decision.Ack(EdiDocumentStatuses.Failed, PurchaseOrderMapper.RejectAll(order, profile, string.Join("; ", result.Errors), shipToId), [.. result.Errors], false);
            }

            string webOrderNumber = (result.Order ?? throw new InvalidOperationException("The chain finished without an order.")).WebOrderNumber;
            return Decision.Created(mapping, webOrderNumber, await OrderIdAsync(webOrderNumber, cancellationToken));
        }
        catch (ErpUnavailableException exception)
        {
            return Decision.Quiet(EdiDocumentStatuses.Failed, mapping, [exception.Message]);
        }
        catch (DbUpdateException)
        {
            if (db.Database.CurrentTransaction is { } open)
            {
                await open.RollbackAsync(CancellationToken.None);
                await open.DisposeAsync();
            }

            db.ChangeTracker.Clear();
            string key = parameter.IdempotencyKey;
            string? raced = await db.Orders.AsNoTracking().Where(o => o.CustomerId == profile.CustomerId && o.IdempotencyKey == key).Select(o => o.WebOrderNumber).SingleOrDefaultAsync(cancellationToken);
            return raced is null
                ? Decision.Quiet(EdiDocumentStatuses.Failed, mapping, ["The order could not be stored."])
                : Decision.Created(mapping, raced, await OrderIdAsync(raced, cancellationToken));
        }
    }

    private Task<int> OrderIdAsync(string webOrderNumber, CancellationToken cancellationToken) =>
        db.Orders.AsNoTracking().Where(order => order.WebOrderNumber == webOrderNumber).Select(order => order.Id).SingleAsync(cancellationToken);

    private async Task<EdiProcessingResult> FinishAsync(
        PartnerRuntime partner,
        InboundResult read,
        int inboundId,
        Decision decision,
        DateTimeOffset now,
        string traceId,
        CancellationToken cancellationToken)
    {
        PartnerProfile profile = partner.Profile;
        PurchaseOrder850 order = read.Document!;
        MappedPurchaseOrder shownMapping = decision.Mapping;
        EdiMapping stored = new InboundResult(profile.Id, read.Segments, read.Envelope, order, shownMapping, null, null, null).ToPlaygroundResult().Mapping!;
        bool hasVariance = decision.RecordVariances && read.Mapping!.Variances.Count > 0;
        EdiDocumentEntity? ack855 = null;
        int lineCount = 0;

        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        EdiDocumentEntity inbound = await db.EdiDocuments.SingleAsync(document => document.Id == inboundId, cancellationToken);
        inbound.Status = decision.Status;
        inbound.OrderId = decision.OrderId;
        inbound.HasVariance = hasVariance;
        inbound.MappingJson = JsonSerializer.Serialize(stored, Json);
        inbound.ErrorsJson = decision.Errors.Count == 0 ? null : JsonSerializer.Serialize(decision.Errors, Json);
        inbound.Summary = Truncate(Describe(decision, order));

        if (decision.OrderId is { } orderId)
        {
            OrderEntity created = await db.Orders.Include(o => o.Lines).Include(o => o.Events).SingleAsync(o => o.Id == orderId, cancellationToken);
            created.PartnerId = profile.Id;
            lineCount = created.Lines.Count;
            created.Events.Add(NewEvent(now, "EdiReceived", $"850 {order.PoNumber} received from {profile.Id}, file {inbound.FileName}", traceId));
        }

        if (hasVariance)
        {
            db.EdiLineVariances.AddRange(read.Mapping!.Variances.Select(variance => new EdiLineVarianceEntity
            {
                DocumentId = inboundId,
                PartnerId = profile.Id,
                PoNumber = order.PoNumber,
                OrderId = decision.OrderId,
                LineNumber = variance.PoLineNumber,
                BuyerPartNumber = variance.BuyerPartNumber,
                ProductId = variance.ProductId,
                Qty = variance.Qty,
                Uom = variance.Uom,
                PoUnitPrice = variance.PoUnitPrice,
                ContractUnitPrice = variance.ContractUnitPrice,
                VariancePercent = variance.VariancePercent,
                DollarImpact = variance.DollarImpact,
                Action = variance.Action,
                WithinTolerance = variance.WithinTolerance,
                ReceivedAt = now,
            }));
        }

        await db.SaveChangesAsync(cancellationToken);
        if (decision.SendAck && profile.Acknowledgments.Send855)
        {
            ControlNumbers control = await numbers.AllocateAsync(profile.Id, cancellationToken);
            string text = Ack855Writer.Write(order, shownMapping, decision.WebOrderNumber, profile, control, now);
            ack855 = await store.AddOutboundAsync(
                new EdiDocumentStore.OutboundDocument(
                    profile.Id,
                    EdiDocumentTypes.PurchaseOrderAck,
                    text,
                    control,
                    now,
                    order.PoNumber,
                    decision.OrderId,
                    inboundId,
                    $"855 {shownMapping.AcknowledgmentType}, {shownMapping.Lines.Count} lines",
                    hasVariance,
                    traceId),
                cancellationToken);
            if (decision.OrderId is { } acknowledgedOrder)
            {
                db.OrderEvents.Add(NewEvent(now, "EdiAcknowledged", $"855 {shownMapping.AcknowledgmentType} sent", traceId, acknowledgedOrder));
                await db.SaveChangesAsync(cancellationToken);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        if (ack855 is not null)
        {
            await store.WriteOutboxFileAsync(ack855, cancellationToken);
        }

        return new EdiProcessingResult(
            inboundId,
            decision.Status,
            decision.WebOrderNumber,
            lineCount,
            read.Envelope,
            shownMapping,
            ack855 is null ? null : shownMapping.AcknowledgmentType,
            decision.Errors);
    }

    private static OrderEventEntity NewEvent(DateTimeOffset at, string step, string message, string traceId, int orderId = 0) =>
        new() { OrderId = orderId, At = at, Step = step, Message = message, TraceId = traceId };

    private static string Describe(Decision decision, PurchaseOrder850 order)
    {
        string lines = order.Lines.Count.ToString(CultureInfo.InvariantCulture);
        return decision.Status switch
        {
            EdiDocumentStatuses.Ordered => $"{lines} lines, order {decision.WebOrderNumber}{Changes(decision.Mapping)}",
            EdiDocumentStatuses.Duplicate => $"Duplicate of an earlier purchase order {order.PoNumber}",
            EdiDocumentStatuses.Held => $"{lines} lines held: a price is beyond tolerance",
            EdiDocumentStatuses.Failed => decision.Errors.Count > 0 ? decision.Errors[0] : "The order could not be created",
            _ => $"{lines} lines, none could be ordered",
        };
    }

    private static string Changes(MappedPurchaseOrder mapping)
    {
        List<string> parts = [];
        AddCount(parts, mapping, LineStatus.PriceChanged, "price changed");
        AddCount(parts, mapping, LineStatus.QuantityChanged, "quantity changed");
        AddCount(parts, mapping, LineStatus.Rejected, "rejected");
        return parts.Count == 0 ? string.Empty : ", " + string.Join(", ", parts);
    }

    private static void AddCount(List<string> parts, MappedPurchaseOrder mapping, LineStatus status, string label)
    {
        int count = mapping.Lines.Count(line => line.Status == status);
        if (count > 0)
        {
            parts.Add($"{count.ToString(CultureInfo.InvariantCulture)} {label}");
        }
    }

    private static string EnvelopeSummary(EnvelopeValidation envelope) =>
        envelope.Errors.Count > 0
            ? $"Envelope {envelope.Status.ToWire()}: {envelope.Errors[0].Message}"
            : $"No purchase order in the interchange ({envelope.Status.ToWire()})";

    private static string Truncate(string text) => text.Length <= 200 ? text : text[..200];

    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;

    private sealed record Decision(
        string Status,
        MappedPurchaseOrder Mapping,
        IReadOnlyList<string> Errors,
        bool SendAck,
        bool RecordVariances,
        string? WebOrderNumber,
        int? OrderId)
    {
        public static Decision Ack(string status, MappedPurchaseOrder mapping, IReadOnlyList<string> errors, bool recordVariances) =>
            new(status, mapping, errors, true, recordVariances, null, null);

        public static Decision Quiet(string status, MappedPurchaseOrder mapping, IReadOnlyList<string>? errors = null) =>
            new(status, mapping, errors ?? [], false, status == EdiDocumentStatuses.Held, null, null);

        public static Decision Created(MappedPurchaseOrder mapping, string webOrderNumber, int orderId) =>
            new(EdiDocumentStatuses.Ordered, mapping, [], true, true, webOrderNumber, orderId);
    }
}
