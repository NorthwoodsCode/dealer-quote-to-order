namespace DealerQuoteToOrder.Edi.X12;

/// <summary>One side of an interchange: how it appears in the ISA and in the GS.</summary>
/// <param name="Qualifier">ISA05 or ISA07.</param>
/// <param name="InterchangeId">ISA06 or ISA08 (padded to 15 on the wire).</param>
/// <param name="GroupId">GS02 or GS03.</param>
public sealed record InterchangeParty(string Qualifier, string InterchangeId, string GroupId);
