using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Edi;
using DealerQuoteToOrder.Api.Erp;
using DealerQuoteToOrder.Api.Security;

namespace DealerQuoteToOrder.Api;

/// <summary>Prints the run-specific facts an operator needs: the admin token, the per-dealer tokens and the database file.</summary>
public static class StartupBanner
{
    /// <summary>Writes the banner to standard output as plain lines, outside the JSON log stream.</summary>
    public static void Print(TextWriter output, AdminToken adminToken, DatabaseOptions database, ErpOptions erp, EdiOptions edi, IReadOnlyList<(string CustomerId, string Token)> dealerTokens)
    {
        string origin = adminToken.WasGenerated ? "generated for this run" : $"from {AdminToken.Variable}";
        output.WriteLine("Northwoods Demo Supply Api");
        output.WriteLine($"  Demo admin token: {adminToken.Value}  ({origin})");
        foreach ((string customerId, string token) in dealerTokens)
        {
            output.WriteLine($"  Dealer token {customerId}: {token}");
        }

        output.WriteLine($"  Database: {database.Path}");
        output.WriteLine($"  ERP base URL: {erp.BaseAddress}");
        output.WriteLine($"  EDI folders: {edi.Root} (inbox/, outbox/, partners/, fixtures/)");
        output.WriteLine("  Demo: fictional company and data");
    }
}
