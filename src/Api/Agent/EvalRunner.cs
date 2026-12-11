using DealerQuoteToOrder.Api.Carts;
using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Domain.Carts;

namespace DealerQuoteToOrder.Api.Agent;

/// <summary>The verdict on one eval task.</summary>
/// <param name="TaskId">The task id.</param>
/// <param name="Passed">True when every call ended as recorded and the final cart matches.</param>
/// <param name="Failures">One line per mismatch; empty when the task passed.</param>
public sealed record EvalResult(string TaskId, bool Passed, IReadOnlyList<string> Failures);

/// <summary>
/// Replays one recorded transcript in process through the same tool layer a live caller uses, as the task's customer on the
/// <c>replay</c> channel, starting from an empty cart, and compares the outcome of every call and the final cart with the recording.
/// </summary>
public sealed class EvalRunner(AppDbContext db, CartRepository carts, CartPresenter presenter, AgentToolInvoker invoker, AgentRateLimiter limiter)
{
    /// <summary>Runs the task. Every task starts with a fresh allowance and an empty cart; the cart is left as the task made it.</summary>
    public async Task<EvalResult> RunAsync(EvalTask task, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(task);
        System.Security.Claims.ClaimsPrincipal? principal = await AgentPrincipals.ForCustomerAsync(db, task.CustomerId, cancellationToken);
        if (principal is null)
        {
            return new EvalResult(task.Id, false, [$"Customer '{task.CustomerId}' has no buyer to act as."]);
        }

        limiter.Reset();
        CartEntity entity = await carts.GetOrCreateAsync(task.CustomerId, cancellationToken);
        await carts.SaveAsync(entity, new Cart(entity.Id, entity.CustomerId, entity.ShipToId, []), cancellationToken);

        List<string> failures = [];
        AgentCaller caller = new(principal, AgentChannel.Replay, task.Id);
        for (int index = 0; index < task.Transcript.Count; index++)
        {
            EvalStep step = task.Transcript[index];
            AgentWire.TryParseTool(step.Tool, out AgentTool tool);
            AgentCallResult result = await invoker.InvokeAsync(caller, tool, step.Arguments, cancellationToken);
            if (result.Outcome.ToWire() != step.Expect)
            {
                failures.Add($"step {index + 1} ({step.Tool}): expected {step.Expect}, got {result.Outcome.ToWire()}{(result.Reason is null ? string.Empty : $" ({result.Reason})")}");
            }
        }

        CartResponse cart = await presenter.PresentAsync(CartRepository.ToDomain(entity), entity.UpdatedAt, entity.AgentPreparedAt, cancellationToken);
        failures.AddRange(CompareCart(task, cart));
        return new EvalResult(task.Id, failures.Count == 0, failures);
    }

    private static List<string> CompareCart(EvalTask task, CartResponse cart)
    {
        List<string> expected = [.. task.ExpectedCart.Lines.OrderBy(line => line.ProductId, StringComparer.Ordinal).ThenBy(line => line.Uom, StringComparer.Ordinal)
            .Select(line => $"{line.ProductId} {line.Uom} x{line.Qty} @ {line.UnitPrice:0.00}")];
        List<string> actual = [.. cart.Lines.OrderBy(line => line.ProductId, StringComparer.Ordinal).ThenBy(line => line.Uom, StringComparer.Ordinal)
            .Select(line => $"{line.ProductId} {line.Uom} x{line.Qty} @ {(line.UnitPrice is null ? "unpriced" : line.UnitPrice.Value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))}")];
        return expected.SequenceEqual(actual, StringComparer.Ordinal)
            ? []
            : [$"final cart: expected [{string.Join("; ", expected)}], got [{string.Join("; ", actual)}]"];
    }
}
