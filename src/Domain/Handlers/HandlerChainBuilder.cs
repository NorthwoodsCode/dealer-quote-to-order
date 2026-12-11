namespace DealerQuoteToOrder.Domain.Handlers;

/// <summary>Links handlers into a chain.</summary>
public static class HandlerChainBuilder
{
    /// <summary>
    /// Builds a chain: sorts the handlers by ascending <see cref="IHandler{TParameter, TResult}.Order"/>,
    /// links each <see cref="IHandler{TParameter, TResult}.NextHandler"/> to the following handler and returns the first.
    /// </summary>
    /// <typeparam name="TParameter">The input every step reads.</typeparam>
    /// <typeparam name="TResult">The result every step may add to.</typeparam>
    /// <param name="handlers">The steps in any order.</param>
    /// <returns>The first step of the chain.</returns>
    /// <exception cref="ArgumentException">The sequence is empty.</exception>
    /// <exception cref="InvalidOperationException">Two handlers share an order.</exception>
    public static IHandler<TParameter, TResult> Build<TParameter, TResult>(IEnumerable<IHandler<TParameter, TResult>> handlers)
    {
        List<IHandler<TParameter, TResult>> ordered = [.. handlers.OrderBy(handler => handler.Order)];
        if (ordered.Count == 0)
        {
            throw new ArgumentException("A chain needs at least one handler.", nameof(handlers));
        }

        for (int index = 1; index < ordered.Count; index++)
        {
            if (ordered[index].Order == ordered[index - 1].Order)
            {
                throw new InvalidOperationException(
                    $"Handlers {ordered[index - 1].GetType().Name} and {ordered[index].GetType().Name} " +
                    $"share order {ordered[index].Order}.");
            }
        }

        for (int index = 0; index < ordered.Count; index++)
        {
            ordered[index].NextHandler = index + 1 < ordered.Count ? ordered[index + 1] : null;
        }

        return ordered[0];
    }
}
