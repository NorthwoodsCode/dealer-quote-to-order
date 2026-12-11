namespace DealerQuoteToOrder.Domain.Wasm;

/// <summary>Entry point required by the WebAssembly SDK; the host calls the exports, not <c>Main</c>.</summary>
public static class Program
{
    /// <summary>Does nothing; the runtime stays alive for the exports.</summary>
    public static void Main()
    {
    }
}
