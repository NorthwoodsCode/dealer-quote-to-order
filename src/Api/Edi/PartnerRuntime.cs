using DealerQuoteToOrder.Edi.Mapping;
using DealerQuoteToOrder.Edi.Partners;

namespace DealerQuoteToOrder.Api.Edi;

/// <summary>Everything the pipeline needs about one trading partner: its profile, item file, contract prices and ship-to codes.</summary>
/// <param name="Profile">The partner profile.</param>
/// <param name="Items">The item cross-reference named by the profile.</param>
/// <param name="Prices">Contract prices of the partner's customer.</param>
/// <param name="ShipToByLocationCode">Partner location code to our ship-to id.</param>
/// <param name="DefaultShipToId">The customer's default ship-to.</param>
public sealed record PartnerRuntime(
    PartnerProfile Profile,
    ItemCrossReference Items,
    IContractPriceSource Prices,
    IReadOnlyDictionary<string, string> ShipToByLocationCode,
    string DefaultShipToId);
