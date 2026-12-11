using DealerQuoteToOrder.Domain.Customers;
using DealerQuoteToOrder.Domain.Preview;
using DealerQuoteToOrder.Domain.Seed;
using DealerQuoteToOrder.Edi.Partners;

namespace DealerQuoteToOrder.Api.Edi;

/// <summary>
/// The trading partners found in <c>EDI_ROOT/partners</c>: one JSON profile and one item CSV each. The folder is read again whenever a
/// file changed, so a partner added while the Api runs shows up without a restart. A profile that does not parse, or whose customer
/// is not seeded, is skipped with a warning.
/// </summary>
public sealed class PartnerDirectory(EdiOptions options, ILogger<PartnerDirectory> logger)
{
    private readonly Lock gate = new();
    private readonly Lazy<SeedSnapshot> seed = new(SeedData.Load);
    private string signature = string.Empty;
    private IReadOnlyList<PartnerRuntime> partners = [];

    /// <summary>Every partner, by id.</summary>
    public IReadOnlyList<PartnerRuntime> All()
    {
        lock (gate)
        {
            string current = Signature();
            if (current != signature)
            {
                partners = Load();
                signature = current;
            }

            return partners;
        }
    }

    /// <summary>Finds a partner by id; null when there is none.</summary>
    public PartnerRuntime? Find(string partnerId) =>
        All().FirstOrDefault(partner => string.Equals(partner.Profile.Id, partnerId, StringComparison.Ordinal));

    private string Signature()
    {
        if (!Directory.Exists(options.PartnersFolder))
        {
            return string.Empty;
        }

        return string.Join(
            '|',
            new DirectoryInfo(options.PartnersFolder).EnumerateFiles()
                .OrderBy(file => file.Name, StringComparer.Ordinal)
                .Select(file => $"{file.Name}:{file.Length}:{file.LastWriteTimeUtc.Ticks}"));
    }

    private List<PartnerRuntime> Load()
    {
        List<PartnerRuntime> loaded = [];
        if (!Directory.Exists(options.PartnersFolder))
        {
            return loaded;
        }

        foreach (string file in Directory.EnumerateFiles(options.PartnersFolder, "*.json").Order(StringComparer.Ordinal))
        {
            try
            {
                loaded.Add(Build(file));
            }
            catch (Exception exception) when (exception is PartnerConfigurationException or IOException or InvalidOperationException)
            {
                logger.LogWarning("Partner file {File} was skipped: {Reason}", Path.GetFileName(file), exception.Message);
            }
        }

        return loaded;
    }

    private PartnerRuntime Build(string file)
    {
        PartnerProfile profile = PartnerProfile.Parse(File.ReadAllText(file));
        string itemsPath = Path.Combine(options.PartnersFolder, Path.GetFileName(profile.ItemCrossReference));
        ItemCrossReference items = ItemCrossReference.Parse(File.ReadAllText(itemsPath));
        Customer customer = seed.Value.Customers.SingleOrDefault(candidate => candidate.Id == profile.CustomerId)
            ?? throw new InvalidOperationException($"customerId {profile.CustomerId} is not a seeded customer.");
        Dictionary<string, string> shipTos = customer.ShipTos
            .Where(shipTo => shipTo.PartnerLocationCode is not null)
            .ToDictionary(shipTo => shipTo.PartnerLocationCode!, shipTo => shipTo.Id, StringComparer.Ordinal);
        return new PartnerRuntime(profile, items, new SeedContractPrices(seed.Value, customer.Id), shipTos, customer.DefaultShipTo.Id);
    }
}
