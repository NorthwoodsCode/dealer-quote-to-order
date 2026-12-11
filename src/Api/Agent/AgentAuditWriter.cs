using System.Diagnostics;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;

namespace DealerQuoteToOrder.Api.Agent;

/// <summary>
/// Writes one audit row per tool call, in a scope of its own so the row is saved with its own SaveChanges even when the call
/// failed halfway and left its context in a bad state.
/// </summary>
public sealed class AgentAuditWriter(IServiceScopeFactory scopes)
{
    /// <summary>Saves the row.</summary>
    /// <param name="caller">Who called.</param>
    /// <param name="tool">The tool called.</param>
    /// <param name="arguments">The arguments as JSON; cut at the column length.</param>
    /// <param name="result">How the call ended.</param>
    /// <param name="customerId">The customer scope, when there was one.</param>
    /// <param name="startedAt">When the call arrived.</param>
    /// <param name="duration">How long it took.</param>
    public async Task WriteAsync(AgentCaller caller, AgentTool tool, string arguments, AgentCallResult result, string? customerId, DateTimeOffset startedAt, TimeSpan duration)
    {
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(result);
        string? reason = result.IsOk ? null : result.Reason;
        await using AsyncServiceScope scope = scopes.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.AgentAudit.Add(new AgentAuditEntity
        {
            At = startedAt,
            Channel = caller.Channel.ToWire(),
            Tool = tool.ToWire(),
            Outcome = result.Outcome.ToWire(),
            CustomerId = customerId,
            UserEmail = Security.DemoClaims.Email(caller.Principal),
            Reason = reason is { Length: > 500 } ? reason[..500] : reason,
            Arguments = arguments.Length > AgentAuditEntity.MaxArgumentsLength ? arguments[..AgentAuditEntity.MaxArgumentsLength] : arguments,
            DurationMs = (int)duration.TotalMilliseconds,
            TraceId = Activity.Current?.TraceId.ToString(),
            ReplayTaskId = caller.ReplayTaskId,
        });
        await db.SaveChangesAsync(CancellationToken.None);
    }
}
