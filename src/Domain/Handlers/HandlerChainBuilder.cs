namespace DealerQuoteToOrder.Domain.Handlers;

/// <summary>Links handlers into a chain.</summary>
public static class HandlerChainBuilder
{
    /// <summary>
    /// Builds a chain. Intended behaviour: sorts the handlers by ascending <see cref="IHandler{TParameter, TResult}.Order"/>,
    /// links each <see cref="IHandler{TParameter, TResult}.NextHandler"/> to the following handler and returns the first.
    /// Throws <see cref="InvalidOperationException"/> when two handlers share an order and
    /// <see cref="ArgumentException"/> when the sequence is empty.
    /// </summary>
    /// <typeparam name="TParameter">The input every step reads.</typeparam>
    /// <typeparam name="TResult">The result every step may add to.</typeparam>
    /// <param name="handlers">The steps in any order.</param>
    /// <returns>The first step of the chain.</returns>
    // HAND-WRITTEN: Brandon Clark
    public static IHandler<TParameter, TResult> Build<TParameter, TResult>(IEnumerable<IHandler<TParameter, TResult>> handlers) =>
        throw new NotImplementedException();
}
