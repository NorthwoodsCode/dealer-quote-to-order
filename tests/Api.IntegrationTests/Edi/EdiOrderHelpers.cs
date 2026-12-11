using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Edi;

/// <summary>Places web orders for the ship and event tests.</summary>
public static class EdiOrderHelpers
{
    /// <summary>Submits a one-line web order as the HOMETOWN buyer and waits until the ERP has confirmed it.</summary>
    public static async Task<OrderDocument> SubmittedWebOrderAsync(this ApiFactory factory)
    {
        using HttpClient buyer = await factory.SignedInAsync("buyer@hometown.demo");
        await buyer.AddLineAsync("LAP-8-PINE", qty: 3);
        OrderSubmittedDocument submitted = await buyer.SubmitOkAsync($"ship-{Guid.NewGuid():N}", new { poNumber = "PO-SHIP-1" });
        return await buyer.WaitForOrderAsync(submitted.WebOrderNumber, "Submitted");
    }

    /// <summary>The digits of an ERP order number, <c>CO000012</c> giving <c>000012</c>.</summary>
    public static string Digits(this OrderDocument order) => order.ErpOrderNumber![2..];

    /// <summary>A client that presents the shared events secret, as the ERP mock does, with no session.</summary>
    public static HttpClient EventsClient(this ApiFactory factory, string? secret = MockErpFactory.EventsSecret)
    {
        HttpClient client = factory.CreateClient();
        if (secret is not null)
        {
            client.DefaultRequestHeaders.Add("X-Erp-Events-Secret", secret);
        }

        return client;
    }
}

/// <summary>Configuration keys the tests change.</summary>
public static class EdiTestKeys
{
    /// <summary>The shared events secret.</summary>
    public const string EventsSecret = "ERP_EVENTS_SECRET";
}
