using DealerQuoteToOrder.Domain.Handlers;
using DealerQuoteToOrder.Domain.Orders;

namespace DealerQuoteToOrder.Api.Extensions;

/// <summary>
/// Step 650, an extension: web orders for LAKESIDE need a job name. It is registered in <c>Program.cs</c> only;
/// no base handler mentions it, which is what the extension model is meant to show.
/// </summary>
public sealed class RequireJobNameForLakeside : HandlerBase<SubmitOrderParameter, SubmitOrderResult>
{
    private const string Customer = "LAKESIDE";

    /// <inheritdoc />
    public override int Order => 650;

    /// <inheritdoc />
    public override Task<SubmitOrderResult> ExecuteAsync(SubmitOrderParameter parameter, SubmitOrderResult result, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        ArgumentNullException.ThrowIfNull(result);
        result.Timeline.Add(nameof(RequireJobNameForLakeside));

        if (parameter.Source == OrderSource.Web && parameter.CustomerId == Customer && string.IsNullOrWhiteSpace(parameter.JobName))
        {
            result.Errors.Add("jobName: LAKESIDE orders need a job name.");
        }

        return NextAsync(parameter, result, ct);
    }
}
