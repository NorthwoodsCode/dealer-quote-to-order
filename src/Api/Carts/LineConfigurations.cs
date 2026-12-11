using DealerQuoteToOrder.Domain.Carts;
using DealerQuoteToOrder.Domain.Catalog;
using DealerQuoteToOrder.Domain.Configurator;

namespace DealerQuoteToOrder.Api.Carts;

/// <summary>The outcome of checking a configuration against its product and model.</summary>
/// <param name="Configuration">The configuration to store, when valid or when none is needed.</param>
/// <param name="Errors">Plain-language reasons the configuration is not acceptable.</param>
public sealed record ConfigurationCheck(LineConfiguration? Configuration, IReadOnlyList<string> Errors)
{
    /// <summary>True when there is nothing to fix.</summary>
    public bool IsValid => Errors.Count == 0;
}

/// <summary>Server-side check that a configured line names the product's model and has zero violations.</summary>
public static class LineConfigurations
{
    /// <summary>Checks the configuration a line claims against the product; plain products must carry none.</summary>
    public static ConfigurationCheck Check(Product product, string? model, IReadOnlyDictionary<string, string>? selections)
    {
        if (!product.IsConfigurable)
        {
            return model is null && selections is null
                ? new ConfigurationCheck(null, [])
                : new ConfigurationCheck(null, [$"Product '{product.Id}' is not configurable."]);
        }

        if (model is null || selections is null)
        {
            return new ConfigurationCheck(null, [$"Product '{product.Id}' needs a configuration with a model and selections."]);
        }

        if (model != product.ConfiguratorModel || !ConfigurableModels.TryGet(model, out IConfigurableModel? found))
        {
            return new ConfigurationCheck(null, [$"Product '{product.Id}' is configured with model '{product.ConfiguratorModel}', not '{model}'."]);
        }

        ConfigurationResult result = found.Validate(selections);
        if (result.Violations.Count > 0)
        {
            return new ConfigurationCheck(null, [.. result.Violations.Select(violation => violation.Message)]);
        }

        return new ConfigurationCheck(
            new LineConfiguration(result.Model, selections, result.Derived, result.Adders.Sum(adder => adder.Amount), result.LeadTimeDays),
            []);
    }
}
