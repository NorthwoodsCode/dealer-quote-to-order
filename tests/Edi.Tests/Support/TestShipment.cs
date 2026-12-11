using DealerQuoteToOrder.Edi.Documents;

namespace DealerQuoteToOrder.Edi.Tests.Support;

/// <summary>The shipment and invoice of the clean fixture order, as the Api would fill them after the ERP ships order W-000001.</summary>
internal static class TestShipment
{
    // Fixed strings the 856 writer places as given. The Api assigns real SSCC-18 numbers from Sscc18.Build; the writer never
    // builds or checks one, so these tests do not depend on the hand-written check digit.
    public const string FirstSscc = "009999990000000011";
    public const string SecondSscc = "009999990000000028";

    public static ShipmentNotice Notice { get; } = new(
        "S000001",
        "4500012345",
        "W-000001",
        "DMFL",
        "BOL000001",
        new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero),
        25.0m,
        [FirstSscc, SecondSscc],
        [
            new ShipmentLine("BB-778812", "TRIMBD-1X4-PN", 24, "EA"),
            new ShipmentLine("BB-100233", "CAULK-WHITE", 10, "CT"),
        ]);

    public static InvoiceDocument Invoice { get; } = new(
        "IN000001",
        new DateTimeOffset(2026, 12, 10, 9, 15, 0, TimeSpan.Zero),
        "4500012345",
        "20261210",
        "W-000001",
        "0007",
        "BigBox Home Centers DC 07",
        "BIGBOX",
        "BigBox Home Centers",
        "Northwoods Demo Supply",
        new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero),
        759.36m,
        [
            new InvoiceLine("BB-778812", "TRIMBD-1X4-PN", 24, "EA", 8.29m),
            new InvoiceLine("BB-100233", "CAULK-WHITE", 10, "CT", 56.04m),
        ]);
}
