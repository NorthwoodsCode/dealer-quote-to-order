using System.Diagnostics.CodeAnalysis;

namespace DealerQuoteToOrder.Domain.Configurator;

/// <summary>Registry of every configurator model.</summary>
public static class ConfigurableModels
{
    /// <summary>Gets every model.</summary>
    public static IReadOnlyList<IConfigurableModel> All { get; } = [new EntryDoorModel()];

    /// <summary>Looks a model up by id.</summary>
    /// <param name="model">Model id.</param>
    /// <param name="found">The model when present.</param>
    /// <returns>True when the model exists.</returns>
    public static bool TryGet(string model, [NotNullWhen(true)] out IConfigurableModel? found)
    {
        found = All.FirstOrDefault(candidate => candidate.Model == model);
        return found is not null;
    }
}
