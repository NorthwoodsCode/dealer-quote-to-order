using System.Text.Json.Nodes;
using DealerQuoteToOrder.Api.Edi;

namespace DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

/// <summary>Builds the temporary EDI folder a test host uses: the repository's partners and fixtures copied, the LAKEPART, HOLDPART and CONTRACTPART partners added, empty inboxes and outboxes.</summary>
public static class EdiTestRoot
{
    /// <summary>The second partner, built from the first partner's profile.</summary>
    public const string SecondPartner = "LAKEPART";

    /// <summary>The third partner, whose price variance policy is <c>hold</c>.</summary>
    public const string HoldPartner = "HOLDPART";

    /// <summary>The fourth partner: BIGBOX's profile without <c>withinTolerancePrice</c> on the HOMETOWN customer, so a line inside the tolerance is acknowledged at the contract price. A customer of its own keeps its certification PO numbers from colliding with LAKEPART's in a shared host.</summary>
    public const string ContractPartner = "CONTRACTPART";

    private const string ItemsFile = "LAKEPART-items.csv";
    private const string HoldItemsFile = "HOLDPART-items.csv";
    private const string ContractItemsFile = "CONTRACTPART-items.csv";

    /// <summary>The cross-reference of the second partner: two items priced for its customer, one sold in larger units.</summary>
    public const string SecondPartnerItems = """
        buyerPartNumber,productId,description
        LP-1001,LAP-8-PINE,Lap siding 8 inch pine
        LP-1002,TRIMBD-1X4-PN,Trim board 1x4 pine
        """;

    /// <summary>The cross-reference of the hold partner: two items priced for its customer.</summary>
    public const string HoldPartnerItems = """
        buyerPartNumber,productId,description
        HP-2001,LAP-8-PINE,Lap siding 8 inch pine
        HP-2002,TRIMBD-1X4-PN,Trim board 1x4 pine
        """;

    /// <summary>Creates the folder at <paramref name="root"/>.</summary>
    public static void Create(string root)
    {
        string repository = EdiOptions.FindRepositoryRoot(AppContext.BaseDirectory)
            ?? throw new InvalidOperationException("The repository root was not found above the test output folder.");
        string source = Path.Combine(repository, "edi");
        Copy(Path.Combine(source, "partners"), Path.Combine(root, "partners"));
        Copy(Path.Combine(source, "fixtures"), Path.Combine(root, "fixtures"));
        WriteSecondPartner(Path.Combine(root, "partners"));
        WriteHoldPartner(Path.Combine(root, "partners"));
        WriteContractPartner(Path.Combine(root, "partners"));
        foreach (string partner in new[] { "BIGBOX", SecondPartner, HoldPartner, ContractPartner })
        {
            Directory.CreateDirectory(Path.Combine(root, "inbox", partner));
            Directory.CreateDirectory(Path.Combine(root, "outbox", partner));
        }
    }

    private static void WriteSecondPartner(string partners)
    {
        JsonObject profile = JsonNode.Parse(File.ReadAllText(Path.Combine(partners, "BIGBOX.json")))!.AsObject();
        profile["id"] = SecondPartner;
        profile["name"] = "Lake Partner Demo";
        profile["customerId"] = "LAKESIDE";
        profile["interchange"]!["partnerId"] = "LAKEPARTDEMO";
        profile["group"]!["partnerId"] = "LAKEPARTDEMO";
        profile["itemCrossReference"] = ItemsFile;
        profile["unitOfMeasureMap"] = new JsonObject();
        profile["priceTolerancePercent"] = 1.0;
        profile["priceVarianceAction"] = "reject-line";
        File.WriteAllText(Path.Combine(partners, SecondPartner + ".json"), profile.ToJsonString());
        File.WriteAllText(Path.Combine(partners, ItemsFile), SecondPartnerItems);
    }

    private static void WriteContractPartner(string partners)
    {
        JsonObject profile = JsonNode.Parse(File.ReadAllText(Path.Combine(partners, "BIGBOX.json")))!.AsObject();
        profile["id"] = ContractPartner;
        profile["name"] = "Contract Price Partner Demo";
        profile["customerId"] = "HOMETOWN";
        profile["interchange"]!["partnerId"] = "CONTRACTPDEMO";
        profile["group"]!["partnerId"] = "CONTRACTPDEMO";
        profile["itemCrossReference"] = ContractItemsFile;
        profile["unitOfMeasureMap"] = new JsonObject();
        profile.Remove("withinTolerancePrice");
        File.WriteAllText(Path.Combine(partners, ContractPartner + ".json"), profile.ToJsonString());
        File.WriteAllText(Path.Combine(partners, ContractItemsFile), SecondPartnerItems);
    }

    private static void WriteHoldPartner(string partners)
    {
        JsonObject profile = JsonNode.Parse(File.ReadAllText(Path.Combine(partners, "BIGBOX.json")))!.AsObject();
        profile["id"] = HoldPartner;
        profile["name"] = "Hold Partner Demo";
        profile["customerId"] = "HOMETOWN";
        profile["interchange"]!["partnerId"] = "HOLDPARTDEMO";
        profile["group"]!["partnerId"] = "HOLDPARTDEMO";
        profile["itemCrossReference"] = HoldItemsFile;
        profile["unitOfMeasureMap"] = new JsonObject();
        profile["priceTolerancePercent"] = 1.0;
        profile["priceVarianceAction"] = "hold";
        File.WriteAllText(Path.Combine(partners, HoldPartner + ".json"), profile.ToJsonString());
        File.WriteAllText(Path.Combine(partners, HoldItemsFile), HoldPartnerItems);
    }

    private static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (string file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            string target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
        }
    }
}
