namespace DealerQuoteToOrder.Domain.Configurator;

/// <summary>A product model that is configured option by option.</summary>
public interface IConfigurableModel
{
    /// <summary>Gets the model id.</summary>
    public string Model { get; }

    /// <summary>Gets the schema clients render.</summary>
    public ConfiguratorSchema Schema { get; }

    /// <summary>Validates selections and computes derived values, bill of materials, adders and lead time.</summary>
    /// <param name="selections">Option id to chosen value. Missing options use their defaults.</param>
    /// <returns>The result; never throws for bad selections.</returns>
    public ConfigurationResult Validate(IReadOnlyDictionary<string, string> selections);
}
