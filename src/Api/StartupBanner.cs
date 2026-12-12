using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Edi;
using DealerQuoteToOrder.Api.Erp;
using DealerQuoteToOrder.Api.Security;

namespace DealerQuoteToOrder.Api;

/// <summary>Prints the run-specific facts an operator needs: the admin token and the database file. Dealer tokens are not printed here: standard output is often a log file, and <c>dev.sh</c> reads them from the ops route for the terminal only.</summary>
public static class StartupBanner
{
    /// <summary>Writes the banner to standard output as plain lines, outside the JSON log stream.</summary>
    public static void Print(TextWriter output, AdminToken adminToken, DatabaseOptions database, ErpOptions erp, EdiOptions edi)
    {
        string origin = adminToken.WasGenerated ? "generated for this run" : $"from {AdminToken.Variable}";
        output.WriteLine("Northwoods Demo Supply Api");
        output.WriteLine($"  Demo admin token: {adminToken.Value}  ({origin})");
        output.WriteLine($"  Database: {database.Path}");
        output.WriteLine($"  ERP base URL: {erp.BaseAddress}");
        output.WriteLine($"  EDI folders: {edi.Root} (inbox/, outbox/, partners/, fixtures/)");
        output.WriteLine("  Demo: fictional company and data");
    }
}
