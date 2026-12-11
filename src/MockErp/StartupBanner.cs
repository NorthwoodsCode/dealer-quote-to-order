using DealerQuoteToOrder.MockErp.Auth;
using DealerQuoteToOrder.MockErp.Events;

namespace DealerQuoteToOrder.MockErp;

/// <summary>Prints the credentials in use so a manual run can be configured without dev.sh.</summary>
public static class StartupBanner
{
    /// <summary>Writes the banner to standard output as plain lines, outside the JSON log stream.</summary>
    public static void Print(TextWriter output, MockErpCredentials credentials, ErpEventsTarget events)
    {
        output.WriteLine("MockErp: unaffiliated mock of an MI-style ERP interface (Simulated)");
        output.WriteLine($"  {MockErpCredentials.ClientIdVariable}={credentials.ClientId}");
        output.WriteLine($"  {MockErpCredentials.ClientSecretVariable}={credentials.ClientSecret}");
        output.WriteLine($"  {MockErpCredentials.ServiceUserVariable}={credentials.ServiceUser}");
        output.WriteLine($"  {MockErpCredentials.ServicePasswordVariable}={credentials.ServicePassword}");
        output.WriteLine(credentials.Generated.Count == 0
            ? "  All credentials came from the environment."
            : $"  Generated for this run: {string.Join(", ", credentials.Generated)}");
        output.WriteLine(events.IsConfigured
            ? $"  Ship events go to {events.ApiUrl}{ErpEventsTarget.EventsPath}"
            : $"  Ship events are off: set {ErpEventsTarget.ApiUrlVariable} and {ErpEventsTarget.SecretVariable} to enable them.");
        output.WriteLine("  Demo: fictional company and data");
    }
}
