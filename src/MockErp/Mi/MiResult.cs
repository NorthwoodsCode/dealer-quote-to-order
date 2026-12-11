namespace DealerQuoteToOrder.MockErp.Mi;

/// <summary>The outcome of one transaction: records on success, or a business error.</summary>
public sealed record MiResult
{
    private MiResult(IReadOnlyList<IReadOnlyDictionary<string, string>> records, string? errorCode, string? errorMessage, string? errorField)
    {
        Records = records;
        ErrorCode = errorCode;
        ErrorMessage = errorMessage;
        ErrorField = errorField;
    }

    /// <summary>Output records, string-valued as MI returns them; empty on failure.</summary>
    public IReadOnlyList<IReadOnlyDictionary<string, string>> Records { get; }

    /// <summary>Mock error code, or null on success.</summary>
    public string? ErrorCode { get; }

    /// <summary>Human-readable error, or null on success.</summary>
    public string? ErrorMessage { get; }

    /// <summary>The input field the error is about, or null.</summary>
    public string? ErrorField { get; }

    /// <summary>True when the transaction succeeded.</summary>
    public bool IsSuccess => ErrorCode is null;

    /// <summary>A success with the given records.</summary>
    public static MiResult Ok(IEnumerable<IReadOnlyDictionary<string, string>> records) => new([.. records], null, null, null);

    /// <summary>A success with one record.</summary>
    public static MiResult Ok(IReadOnlyDictionary<string, string> record) => new([record], null, null, null);

    /// <summary>A business failure.</summary>
    public static MiResult Fail(string errorCode, string errorMessage, string? errorField = null) =>
        new([], errorCode, errorMessage, errorField);
}
