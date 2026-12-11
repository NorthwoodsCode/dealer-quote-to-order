namespace DealerQuoteToOrder.Edi.X12;

/// <summary>Thrown when X12 text cannot be read at all: a bad ISA, a missing terminator, an empty segment. Envelope rule breaks (counts, control numbers) are not exceptions; they become 997 errors.</summary>
public sealed class EdiFormatException : Exception
{
    /// <summary>Creates the exception with a message that names the problem.</summary>
    /// <param name="message">What was wrong with the text.</param>
    public EdiFormatException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with a message and the position in the text where the problem was found.</summary>
    /// <param name="message">What was wrong with the text.</param>
    /// <param name="offset">Zero-based character offset in the text.</param>
    public EdiFormatException(string message, int offset)
        : base($"{message} (at offset {offset})")
    {
        Offset = offset;
    }

    /// <summary>Gets the zero-based character offset of the problem, when known.</summary>
    public int? Offset { get; }
}
