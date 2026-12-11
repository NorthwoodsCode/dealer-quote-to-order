namespace DealerQuoteToOrder.MockErp.Mi;

/// <summary>Dependency-injection registration for MI programs.</summary>
public static class MiProgramRegistration
{
    /// <summary>Registers a program so the execute endpoint can dispatch to it.</summary>
    public static IServiceCollection AddMiProgram<TProgram>(this IServiceCollection services)
        where TProgram : class, IMiProgram =>
        services.AddSingleton<IMiProgram, TProgram>();
}
