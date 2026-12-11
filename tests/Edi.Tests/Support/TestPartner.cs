using DealerQuoteToOrder.Domain.Preview;
using DealerQuoteToOrder.Domain.Seed;
using DealerQuoteToOrder.Edi.Partners;

namespace DealerQuoteToOrder.Edi.Tests.Support;

/// <summary>The committed BIGBOX profile and cross-reference, the seeded prices and the seeded ship-tos, and the fixed clock and file helpers every golden test shares.</summary>
internal static class TestPartner
{
    public static readonly DateTimeOffset Clock = new(2026, 12, 10, 9, 30, 0, TimeSpan.Zero);

    private static readonly SeedSnapshot Seed = SeedData.Load();

    public static PartnerProfile Profile { get; } = PartnerProfile.Parse(File.ReadAllText(PartnerFile("BIGBOX.json")));

    public static ItemCrossReference Items { get; } = ItemCrossReference.Parse(File.ReadAllText(PartnerFile("BIGBOX-items.csv")));

    public static SeedContractPrices Prices { get; } = new(Seed, "BIGBOX");

    public static IReadOnlyDictionary<string, string> ShipTos { get; } = Seed.Customers.Single(customer => customer.Id == "BIGBOX").ShipTos
        .Where(shipTo => shipTo.PartnerLocationCode is not null)
        .ToDictionary(shipTo => shipTo.PartnerLocationCode!, shipTo => shipTo.Id);

    public static string DefaultShipTo { get; } = Seed.Customers.Single(customer => customer.Id == "BIGBOX").DefaultShipTo.Id;

    public static string PartnerFile(string name) => Path.Combine(AppContext.BaseDirectory, "edi", "partners", name);

    public static string FixtureFile(string name) => Path.Combine(AppContext.BaseDirectory, "edi", "fixtures", name);

    public static string Fixture(string name) => File.ReadAllText(FixtureFile($"{name}.850.edi"));

    public static string Golden(string fileName) => File.ReadAllText(FixtureFile(Path.Combine("expected", fileName)));

    public static PartnerProfile WithAction(string action, decimal tolerance = 2m) =>
        Profile with { PriceVarianceAction = action, PriceTolerancePercent = tolerance };
}
