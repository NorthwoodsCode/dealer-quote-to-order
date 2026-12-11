using System.Text.Json.Serialization;

namespace DealerQuoteToOrder.MockErp.Mi;

/// <summary>One result of the execute envelope.</summary>
/// <param name="Transaction">Transaction name.</param>
/// <param name="Records">Output records; empty on failure.</param>
/// <param name="ErrorMessage">Error text, omitted on success.</param>
/// <param name="ErrorCode">Mock error code, omitted on success.</param>
/// <param name="ErrorField">Offending input field, omitted when not applicable.</param>
public sealed record ExecuteResult(
    string Transaction,
    IReadOnlyList<IReadOnlyDictionary<string, string>> Records,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ErrorMessage,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ErrorCode,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ErrorField);

/// <summary>The execute envelope of the MockErp contract; the counter is spelled as the modeled platform spells it.</summary>
/// <param name="Program">Program name.</param>
/// <param name="Transaction">Transaction name.</param>
/// <param name="Results">Always one result.</param>
/// <param name="NrOfSuccessfullTransactions">1 on success.</param>
/// <param name="NrOfFailedTransactions">1 on a business error.</param>
/// <param name="NrOfNotProcessedTransactions">Always 0.</param>
/// <param name="WasTerminated">Always false.</param>
public sealed record ExecuteEnvelope(
    string Program,
    string Transaction,
    IReadOnlyList<ExecuteResult> Results,
    int NrOfSuccessfullTransactions,
    int NrOfFailedTransactions,
    int NrOfNotProcessedTransactions,
    bool WasTerminated)
{
    /// <summary>Wraps one transaction outcome.</summary>
    public static ExecuteEnvelope From(string program, string transaction, MiResult result) =>
        new(
            program,
            transaction,
            [new ExecuteResult(transaction, result.Records, result.ErrorMessage, result.ErrorCode, result.ErrorField)],
            result.IsSuccess ? 1 : 0,
            result.IsSuccess ? 0 : 1,
            0,
            false);
}
