namespace DealerQuoteToOrder.Api.Erp;

/// <summary>The ERP answered with a business error inside its envelope.</summary>
public sealed class ErpBusinessException : Exception
{
    /// <summary>Creates the exception from the envelope's error fields.</summary>
    public ErpBusinessException(string code, string message, string? field)
        : base(message)
    {
        Code = code;
        Field = field;
    }

    /// <summary>The ERP error code, such as <c>UNKNOWN_ITEM</c>.</summary>
    public string Code { get; }

    /// <summary>The input field the error is about, when the ERP named one.</summary>
    public string? Field { get; }
}

/// <summary>The ERP could not be reached or did not answer usefully: transport error, timeout, 5xx, rejected token or open circuit.</summary>
public sealed class ErpUnavailableException : Exception
{
    /// <summary>Creates the exception with a reason.</summary>
    public ErpUnavailableException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with a reason and the underlying failure.</summary>
    public ErpUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
