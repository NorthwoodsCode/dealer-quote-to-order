namespace DealerQuoteToOrder.Api;

/// <summary>
/// Anchors <c>WebApplicationFactory</c> and assembly-version lookups to this assembly.
/// </summary>
public sealed class ApiAssembly
{
    private ApiAssembly()
    {
    }

    /// <summary>Informational version of the running Api, for the health endpoint.</summary>
    public static string Version { get; } =
        typeof(ApiAssembly).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), inherit: false)
            is [System.Reflection.AssemblyInformationalVersionAttribute attribute]
            ? attribute.InformationalVersion
            : "0.0.0";
}
