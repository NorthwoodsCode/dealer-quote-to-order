using DealerQuoteToOrder.Edi.Documents;
using DealerQuoteToOrder.Edi.Envelope;
using DealerQuoteToOrder.Edi.Mapping;
using DealerQuoteToOrder.Edi.Playground;
using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Pipeline;

/// <summary>Everything the pure inbound pipeline produced for one document. Nothing is stored; the Api and the browser preview both build on this.</summary>
/// <param name="PartnerId">The partner the document was run against; empty when no profile was used.</param>
/// <param name="Segments">The segments read; empty when the ISA could not be read.</param>
/// <param name="Envelope">The envelope check; null when the ISA could not be read.</param>
/// <param name="Document">The first accepted 850; null when none was accepted.</param>
/// <param name="Mapping">The mapping of that 850; null without one or without a profile.</param>
/// <param name="Ack997">The 997 text; null when the ISA could not be read.</param>
/// <param name="Ack855">The 855 text; present when the envelope was not rejected and the mapping did not hold the document.</param>
/// <param name="ReaderError">The reader's message when the text could not be read at all.</param>
public sealed record InboundResult(
    string PartnerId,
    IReadOnlyList<Segment> Segments,
    EnvelopeValidation? Envelope,
    PurchaseOrder850? Document,
    MappedPurchaseOrder? Mapping,
    string? Ack997,
    string? Ack855,
    string? ReaderError)
{
    /// <summary>Converts the result to the storefront contract's <c>EdiPlaygroundResult</c> shape.</summary>
    public EdiPlaygroundResult ToPlaygroundResult() => PlaygroundConverter.Convert(this);
}
