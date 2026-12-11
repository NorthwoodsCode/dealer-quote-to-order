using DealerQuoteToOrder.Edi.Envelope;
using DealerQuoteToOrder.Edi.Mapping;

namespace DealerQuoteToOrder.Api.Edi;

/// <summary>What processing one inbound file produced.</summary>
/// <param name="DocumentId">The stored 850 row.</param>
/// <param name="Status">The 850's final status.</param>
/// <param name="WebOrderNumber">The order created, when one was.</param>
/// <param name="OrderLineCount">Lines on that order; 0 when none was created.</param>
/// <param name="Envelope">The envelope check; null when the text could not be read.</param>
/// <param name="Mapping">The mapping that was acknowledged; null without a purchase order.</param>
/// <param name="Ack855Type">BAK02 of the 855 written; null when no 855 was written.</param>
/// <param name="Errors">Why the document ended <c>Failed</c>, or the reader's message.</param>
public sealed record EdiProcessingResult(
    int DocumentId,
    string Status,
    string? WebOrderNumber,
    int OrderLineCount,
    EnvelopeValidation? Envelope,
    MappedPurchaseOrder? Mapping,
    string? Ack855Type,
    IReadOnlyList<string> Errors);
