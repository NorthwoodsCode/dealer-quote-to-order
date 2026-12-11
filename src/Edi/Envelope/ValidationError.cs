namespace DealerQuoteToOrder.Edi.Envelope;

/// <summary>One thing wrong with an interchange.</summary>
/// <param name="Code">The X12 code as written to AK502 or AK905, or <c>ISA06</c>, <c>ISA08</c>, <c>ISA13</c>, <c>IEA01</c> for interchange-level problems, or <c>READER</c> when the text could not be read.</param>
/// <param name="Message">Plain-language description.</param>
/// <param name="SegmentId">The segment concerned, when there is one.</param>
/// <param name="SegmentPosition">The segment's position in the interchange, when there is one.</param>
public sealed record ValidationError(string Code, string Message, string? SegmentId = null, int? SegmentPosition = null);
