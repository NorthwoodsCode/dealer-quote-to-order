using System.Text.RegularExpressions;
using DealerQuoteToOrder.Domain.Handlers;
using DealerQuoteToOrder.Domain.Orders;

namespace DealerQuoteToOrder.Api.Handlers;

/// <summary>
/// Step 700: the purchase order number is required, at most 20 characters and limited to letters, digits, space, dash, slash and dot;
/// the job name may have at most 30 characters and the notes at most 500.
/// </summary>
public sealed partial class ApplyPoRules : HandlerBase<SubmitOrderParameter, SubmitOrderResult>
{
    private const int MaxPoLength = 20;
    private const int MaxJobNameLength = 30;
    private const int MaxNotesLength = 500;

    /// <inheritdoc />
    public override int Order => 700;

    /// <inheritdoc />
    public override Task<SubmitOrderResult> ExecuteAsync(SubmitOrderParameter parameter, SubmitOrderResult result, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        ArgumentNullException.ThrowIfNull(result);
        result.Timeline.Add(nameof(ApplyPoRules));

        string po = parameter.PoNumber?.Trim() ?? string.Empty;
        if (po.Length == 0)
        {
            result.Errors.Add("poNumber: A PO number is required.");
        }
        else if (po.Length > MaxPoLength)
        {
            result.Errors.Add($"poNumber: A PO number has at most {MaxPoLength} characters.");
        }
        else if (!AllowedPo().IsMatch(po))
        {
            result.Errors.Add("poNumber: A PO number may contain letters, digits, spaces, dashes, slashes and dots only.");
        }

        if (parameter.JobName is { Length: > MaxJobNameLength })
        {
            result.Errors.Add($"jobName: A job name has at most {MaxJobNameLength} characters.");
        }

        if (parameter.Notes is { Length: > MaxNotesLength })
        {
            result.Errors.Add($"notes: Notes have at most {MaxNotesLength} characters.");
        }

        return NextAsync(parameter, result, ct);
    }

    [GeneratedRegex(@"^[A-Za-z0-9 \-/.]+$")]
    private static partial Regex AllowedPo();
}
