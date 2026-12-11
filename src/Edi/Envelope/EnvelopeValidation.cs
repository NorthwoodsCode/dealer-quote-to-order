namespace DealerQuoteToOrder.Edi.Envelope;

/// <summary>Everything the envelope check found, and what the 997 needs to say about it.</summary>
/// <param name="Status">The overall outcome.</param>
/// <param name="InterchangeControlNumber">ISA13, trimmed; empty when there is no ISA.</param>
/// <param name="GroupControlNumber">GS06 of the first group, or empty.</param>
/// <param name="TransactionControlNumber">ST02 of the first transaction set, or empty.</param>
/// <param name="SenderId">ISA06, trimmed.</param>
/// <param name="ReceiverId">ISA08, trimmed.</param>
/// <param name="Errors">Every problem found, interchange level first.</param>
/// <param name="Interchange">The parsed structure; null when the segments held no ISA.</param>
/// <param name="Groups">One entry per functional group.</param>
public sealed record EnvelopeValidation(
    ValidationStatus Status,
    string InterchangeControlNumber,
    string GroupControlNumber,
    string TransactionControlNumber,
    string SenderId,
    string ReceiverId,
    IReadOnlyList<ValidationError> Errors,
    Interchange? Interchange,
    IReadOnlyList<GroupValidation> Groups)
{
    /// <summary>Every transaction set check in the interchange, in order.</summary>
    public IEnumerable<TransactionSetValidation> Sets => Groups.SelectMany(group => group.Sets);
}
