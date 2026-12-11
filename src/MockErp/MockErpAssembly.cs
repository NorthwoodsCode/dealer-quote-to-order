namespace DealerQuoteToOrder.MockErp;

/// <summary>
/// Anchors <c>WebApplicationFactory</c> and assembly-version lookups to this assembly.
/// </summary>
public sealed class MockErpAssembly
{
    private MockErpAssembly()
    {
    }

    /// <summary>Informational version of the running mock, for the health endpoint.</summary>
    public static string Version { get; } =
        typeof(MockErpAssembly).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), inherit: false)
            is [System.Reflection.AssemblyInformationalVersionAttribute attribute]
            ? attribute.InformationalVersion
            : "0.0.0";
}
