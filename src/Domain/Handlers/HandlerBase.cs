namespace DealerQuoteToOrder.Domain.Handlers;

/// <summary>Base class for chain steps. Derived steps do their work and call <see cref="NextAsync"/> to pass on.</summary>
/// <typeparam name="TParameter">The input every step reads.</typeparam>
/// <typeparam name="TResult">The result every step may add to.</typeparam>
public abstract class HandlerBase<TParameter, TResult> : IHandler<TParameter, TResult>
{
    /// <inheritdoc />
    public abstract int Order { get; }

    /// <inheritdoc />
    public IHandler<TParameter, TResult>? NextHandler { get; set; }

    /// <inheritdoc />
    public abstract Task<TResult> ExecuteAsync(TParameter parameter, TResult result, CancellationToken ct);

    /// <summary>
    /// Passes control on: calls <see cref="NextHandler"/>.ExecuteAsync when a next handler exists and
    /// otherwise returns <paramref name="result"/> unchanged.
    /// </summary>
    /// <param name="parameter">The input.</param>
    /// <param name="result">The result so far.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The result from the rest of the chain.</returns>
    protected Task<TResult> NextAsync(TParameter parameter, TResult result, CancellationToken ct) =>
        NextHandler is null ? Task.FromResult(result) : NextHandler.ExecuteAsync(parameter, result, ct);
}
