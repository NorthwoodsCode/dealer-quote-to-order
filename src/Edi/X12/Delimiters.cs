namespace DealerQuoteToOrder.Edi.X12;

/// <summary>The three separators an interchange declares in its ISA segment. Never hard-coded: every reader and writer takes them from here.</summary>
/// <param name="Element">Separates the elements of a segment (ISA position 4, conventionally <c>*</c>).</param>
/// <param name="Component">Separates the components of a composite element (ISA16, conventionally <c>&gt;</c>).</param>
/// <param name="Segment">Ends a segment (the character after ISA16, conventionally <c>~</c>).</param>
public sealed record Delimiters(char Element, char Component, char Segment)
{
    /// <summary>The conventional separators <c>*</c>, <c>&gt;</c> and <c>~</c>.</summary>
    public static Delimiters Default { get; } = new('*', '>', '~');

    /// <summary>Reports whether the three characters are distinct, which is the only rule X12 imposes on them.</summary>
    public bool AreDistinct => Element != Component && Element != Segment && Component != Segment;
}
