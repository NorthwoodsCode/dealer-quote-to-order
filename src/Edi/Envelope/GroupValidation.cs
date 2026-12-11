namespace DealerQuoteToOrder.Edi.Envelope;

/// <summary>The 997 outcome of one functional group: an AK1 to AK9 block.</summary>
/// <param name="Group">The group checked.</param>
/// <param name="Status">AK901.</param>
/// <param name="Codes">AK905 and following codes, at most five.</param>
/// <param name="Sets">One entry per transaction set, in order.</param>
/// <param name="Included">AK902: the number of sets the GE declares, or the number found when it declares none.</param>
public sealed record GroupValidation(FunctionalGroup Group, ValidationStatus Status, IReadOnlyList<string> Codes, IReadOnlyList<TransactionSetValidation> Sets, int Included)
{
    /// <summary>AK904: sets that were accepted, with or without errors.</summary>
    public int Accepted => Sets.Count(set => set.Status != ValidationStatus.Rejected);

    /// <summary>AK901: <c>A</c>, <c>E</c>, <c>R</c>, or <c>P</c> when some sets were accepted and others rejected.</summary>
    public string Code => Status != ValidationStatus.Rejected && Accepted < Sets.Count ? "P" : Status.ToCode();
}
