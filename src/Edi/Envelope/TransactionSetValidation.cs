namespace DealerQuoteToOrder.Edi.Envelope;

/// <summary>The 997 outcome of one transaction set: an AK2 loop.</summary>
/// <param name="Set">The set checked.</param>
/// <param name="Status">AK501.</param>
/// <param name="Codes">AK502 codes, at most five, distinct.</param>
/// <param name="Notes">AK3 segment notes.</param>
public sealed record TransactionSetValidation(TransactionSet Set, ValidationStatus Status, IReadOnlyList<string> Codes, IReadOnlyList<SegmentNote> Notes);
