namespace DealerQuoteToOrder.Domain.Handlers;

/// <summary>One step of a chain of responsibility.</summary>
/// <typeparam name="TParameter">The input every step reads.</typeparam>
/// <typeparam name="TResult">The result every step may add to.</typeparam>
public interface IHandler<TParameter, TResult>
{
    /// <summary>Gets the position of the step; lower runs first.</summary>
    public int Order { get; }

    /// <summary>Gets or sets the step that runs after this one, or null at the end of the chain.</summary>
    public IHandler<TParameter, TResult>? NextHandler { get; set; }

    /// <summary>Runs this step and, unless it stops the chain, the rest.</summary>
    /// <param name="parameter">The input.</param>
    /// <param name="result">The result so far.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The result after this step and the steps after it.</returns>
    public Task<TResult> ExecuteAsync(TParameter parameter, TResult result, CancellationToken ct);
}
