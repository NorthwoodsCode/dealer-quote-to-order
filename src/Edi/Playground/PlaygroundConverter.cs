using DealerQuoteToOrder.Edi.Documents;
using DealerQuoteToOrder.Edi.Envelope;
using DealerQuoteToOrder.Edi.Mapping;
using DealerQuoteToOrder.Edi.Pipeline;
using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Playground;

/// <summary>Converts pipeline results to the storefront contract's DTO shapes.</summary>
public static class PlaygroundConverter
{
    /// <summary>Converts an inbound result.</summary>
    /// <param name="result">The pipeline result.</param>
    public static EdiPlaygroundResult Convert(InboundResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new EdiPlaygroundResult(
            result.PartnerId,
            [.. result.Segments.Select(Segment)],
            Envelope(result),
            result.Document is null ? null : Order(result.Document),
            result.Mapping is null ? null : Mapping(result.Mapping),
            result.Ack997,
            result.Ack855);
    }

    /// <summary>Converts an inspection result (no partner) to the parse shape.</summary>
    /// <param name="result">The result of <see cref="EdiInboundPipeline.Inspect"/>.</param>
    public static EdiParseResult ConvertParse(InboundResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new EdiParseResult(
            [.. result.Segments.Select(Segment)],
            Envelope(result),
            result.Document is null ? null : Order(result.Document),
            result.ReaderError);
    }

    private static EdiSegment Segment(Segment segment) => new(segment.Position, segment.Id, segment.Elements);

    private static EdiEnvelopeValidation Envelope(InboundResult result)
    {
        if (result.Envelope is null)
        {
            return new EdiEnvelopeValidation(
                ValidationStatus.Rejected.ToWire(),
                null,
                null,
                null,
                null,
                null,
                [new EdiValidationError("READER", result.ReaderError ?? "The text could not be read.", null, null)]);
        }

        EnvelopeValidation envelope = result.Envelope;
        return new EdiEnvelopeValidation(
            envelope.Status.ToWire(),
            NullIfEmpty(envelope.InterchangeControlNumber),
            NullIfEmpty(envelope.GroupControlNumber),
            NullIfEmpty(envelope.TransactionControlNumber),
            NullIfEmpty(envelope.SenderId),
            NullIfEmpty(envelope.ReceiverId),
            [.. envelope.Errors.Select(error => new EdiValidationError(error.Code, error.Message, error.SegmentId, error.SegmentPosition))]);
    }

    private static EdiPurchaseOrder Order(PurchaseOrder850 order) => new(
        order.PoNumber,
        order.Purpose,
        order.OrderType,
        order.PoDate,
        order.RequestedDeliveryDate,
        order.Department,
        order.ShipToLocationCode,
        order.ShipToName,
        [.. order.Lines.Select(line => new EdiPurchaseOrderLine(line.LineNumber, line.Qty, line.Uom, line.UnitPrice, line.ProductIds, line.Description))],
        order.LineCountDeclared);

    private static EdiMapping Mapping(MappedPurchaseOrder mapping) => new(
        mapping.CustomerId,
        mapping.ShipToId,
        mapping.ShipToError,
        mapping.RequestedDeliveryDate,
        [.. mapping.Lines.Select(line => new EdiMappedLine(
            line.PoLineNumber,
            line.BuyerPartNumber,
            line.ProductId,
            line.ProductName,
            line.Uom,
            line.Qty,
            line.PoUnitPrice,
            line.ContractUnitPrice,
            line.UnitPrice,
            line.Status.ToWire(),
            line.Reason,
            line.VariancePercent,
            line.DollarImpact,
            line.WithinTolerance))],
        mapping.Hold,
        mapping.AcknowledgmentType);

    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;
}
