using DealerQuoteToOrder.Domain.Configurator;

namespace DealerQuoteToOrder.Domain.Pricing;

/// <summary>The price of a configured unit.</summary>
/// <param name="Base">List price of the base product.</param>
/// <param name="Adders">Price adders from the selections.</param>
/// <param name="ContractAdjustment">Contract price minus list price; negative for a discount.</param>
/// <param name="Total">Contract price plus all adders.</param>
public sealed record ConfiguredPrice(
    decimal Base,
    IReadOnlyList<PriceAdder> Adders,
    decimal ContractAdjustment,
    decimal Total);

/// <summary>Combines the ERP-priced base with the configurator's adders.</summary>
public static class ConfiguredPricing
{
    /// <summary>Composes the price of a configured unit.</summary>
    /// <param name="validation">The validated configuration.</param>
    /// <param name="listBase">The ERP list price of the base product.</param>
    /// <param name="contractBase">The ERP contract price of the base product for this customer.</param>
    /// <returns>The composed price.</returns>
    public static ConfiguredPrice Compose(ConfigurationResult validation, decimal listBase, decimal contractBase)
    {
        ArgumentNullException.ThrowIfNull(validation);

        return new ConfiguredPrice(
            listBase,
            validation.Adders,
            contractBase - listBase,
            contractBase + validation.Adders.Sum(adder => adder.Amount));
    }
}
