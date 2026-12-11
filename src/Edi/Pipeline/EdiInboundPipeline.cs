using DealerQuoteToOrder.Edi.Acknowledgments;
using DealerQuoteToOrder.Edi.Documents;
using DealerQuoteToOrder.Edi.Envelope;
using DealerQuoteToOrder.Edi.Mapping;
using DealerQuoteToOrder.Edi.Partners;
using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Pipeline;

/// <summary>
/// The pure inbound path: read segments, check the envelope, write the 997, read the first accepted 850, map it and write the 855.
/// No I/O, no clock, no state: the same inputs always give the same text. The duplicate-PO check and everything after it belong to
/// the Api, which has history. Only the first accepted 850 of an interchange is mapped.
/// </summary>
public static class EdiInboundPipeline
{
    /// <summary>Runs the pipeline on interchange text.</summary>
    /// <param name="content">The X12 text.</param>
    /// <param name="profile">The partner profile.</param>
    /// <param name="items">The partner's item cross-reference.</param>
    /// <param name="prices">Contract prices for the partner's customer.</param>
    /// <param name="shipToByLocationCode">Partner location code to our ship-to id.</param>
    /// <param name="defaultShipToId">The ship-to used when the 850 names none.</param>
    /// <param name="numbers">Control numbers for the acknowledgments' own envelopes.</param>
    /// <param name="now">The moment to stamp on the acknowledgments.</param>
    public static InboundResult Run(
        string content,
        PartnerProfile profile,
        ItemCrossReference items,
        IContractPriceSource prices,
        IReadOnlyDictionary<string, string> shipToByLocationCode,
        string defaultShipToId,
        ControlNumbers numbers,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(profile);
        IReadOnlyList<Segment> segments;
        try
        {
            segments = SegmentReader.Read(content);
        }
        catch (EdiFormatException exception)
        {
            return new InboundResult(profile.Id, [], null, null, null, null, null, exception.Message);
        }

        return RunSegments(segments, profile, items, prices, shipToByLocationCode, defaultShipToId, numbers, now);
    }

    /// <summary>Runs the pipeline on segments that are already read. <see cref="Run"/> calls this after reading the text.</summary>
    /// <param name="segments">The segments, the ISA first.</param>
    /// <param name="profile">The partner profile.</param>
    /// <param name="items">The partner's item cross-reference.</param>
    /// <param name="prices">Contract prices for the partner's customer.</param>
    /// <param name="shipToByLocationCode">Partner location code to our ship-to id.</param>
    /// <param name="defaultShipToId">The ship-to used when the 850 names none.</param>
    /// <param name="numbers">Control numbers for the acknowledgments' own envelopes.</param>
    /// <param name="now">The moment to stamp on the acknowledgments.</param>
    public static InboundResult RunSegments(
        IReadOnlyList<Segment> segments,
        PartnerProfile profile,
        ItemCrossReference items,
        IContractPriceSource prices,
        IReadOnlyDictionary<string, string> shipToByLocationCode,
        string defaultShipToId,
        ControlNumbers numbers,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(segments);
        ArgumentNullException.ThrowIfNull(profile);
        EnvelopeValidation envelope = EnvelopeValidator.Validate(segments, profile);
        string ack997 = Ack997Writer.Write(envelope, profile, numbers, now);

        PurchaseOrder850? document = FirstAcceptedOrder(envelope, profile);
        if (document is null)
        {
            return new InboundResult(profile.Id, segments, envelope, null, null, ack997, null, null);
        }

        MappedPurchaseOrder mapping = PurchaseOrderMapper.Map(document, profile, items, prices, shipToByLocationCode, defaultShipToId);
        string? ack855 = mapping.Hold ? null : Ack855Writer.Write(document, mapping, null, profile, numbers, now);
        return new InboundResult(profile.Id, segments, envelope, document, mapping, ack997, ack855, null);
    }

    /// <summary>Reads and checks interchange text without a partner: segments, envelope validation without the profile checks, and the first accepted 850.</summary>
    /// <param name="content">The X12 text.</param>
    public static InboundResult Inspect(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        IReadOnlyList<Segment> segments;
        try
        {
            segments = SegmentReader.Read(content);
        }
        catch (EdiFormatException exception)
        {
            return new InboundResult(string.Empty, [], null, null, null, null, null, exception.Message);
        }

        EnvelopeValidation envelope = EnvelopeValidator.Validate(segments, null);
        return new InboundResult(string.Empty, segments, envelope, FirstAcceptedOrder(envelope, null), null, null, null, null);
    }

    private static PurchaseOrder850? FirstAcceptedOrder(EnvelopeValidation envelope, PartnerProfile? profile)
    {
        TransactionSetValidation? set = envelope.Sets.FirstOrDefault(candidate => candidate.Set.Id == "850" && candidate.Status != ValidationStatus.Rejected);
        return set is null ? null : PurchaseOrder850Reader.Read(set.Set, profile).Order;
    }
}
