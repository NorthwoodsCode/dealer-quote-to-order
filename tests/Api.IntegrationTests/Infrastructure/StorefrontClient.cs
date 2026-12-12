using System.Net;
using System.Net.Http.Json;

namespace DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

/// <summary>Buyer-flow helpers shared by the cart, order and handler tests.</summary>
public static class StorefrontClient
{
    /// <summary>The cart route.</summary>
    public static readonly Uri Cart = new("/api/v1/carts/current", UriKind.Relative);

    /// <summary>The cart line collection route.</summary>
    public static readonly Uri CartLines = new("/api/v1/carts/current/cartlines", UriKind.Relative);

    /// <summary>The orders route.</summary>
    public static readonly Uri Orders = new("/api/v1/orders", UriKind.Relative);

    /// <summary>Creates a client signed in as the user, with the ERP switched on and the cart emptied.</summary>
    public static async Task<HttpClient> SignedInAsync(this ApiFactory factory, string email)
    {
        factory.ErpDown = false;
        HttpClient client = factory.CreateClient();
        using HttpResponseMessage signIn = await client.SignInAsync(email);
        signIn.StatusCode.ShouldBe(HttpStatusCode.Created);
        await client.EmptyCartAsync();
        return client;
    }

    /// <summary>Creates a client signed in as the user without touching the cart: the storefront's view of what an agent prepared.</summary>
    public static async Task<HttpClient> SignedInKeepingCartAsync(this ApiFactory factory, string email)
    {
        HttpClient client = factory.CreateClient();
        using HttpResponseMessage signIn = await client.SignInAsync(email);
        signIn.StatusCode.ShouldBe(HttpStatusCode.Created);
        return client;
    }

    /// <summary>Creates a client signed in as the ops user, who has no customer and no cart.</summary>
    public static async Task<HttpClient> SignedInOpsAsync(this ApiFactory factory)
    {
        factory.ErpDown = false;
        HttpClient client = factory.CreateClient();
        using HttpResponseMessage signIn = await client.SignInAsync("ops@northwoods.demo");
        signIn.StatusCode.ShouldBe(HttpStatusCode.Created);
        return client;
    }

    /// <summary>Creates a client signed in as the ops user on a host built with <see cref="ApiFactory.WithSettings"/>.</summary>
    public static async Task<HttpClient> SignedInOpsAsync(this Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<ApiAssembly> host)
    {
        HttpClient client = host.CreateClient();
        using HttpResponseMessage signIn = await client.SignInAsync("ops@northwoods.demo");
        signIn.StatusCode.ShouldBe(HttpStatusCode.Created);
        return client;
    }

    /// <summary>Removes every line of the signed-in buyer's cart.</summary>
    public static async Task EmptyCartAsync(this HttpClient client)
    {
        using HttpResponseMessage response = await client.GetAsync(Cart, TestContext.Current.CancellationToken);
        CartDocument cart = await response.ReadAsync<CartDocument>();
        foreach (CartLineDocument line in cart.Lines)
        {
            using HttpResponseMessage removed = await client.DeleteAsync(new Uri($"/api/v1/carts/current/cartlines/{line.Id}", UriKind.Relative), TestContext.Current.CancellationToken);
            removed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }
    }

    /// <summary>Adds a plain line and checks it was created.</summary>
    public static async Task<CartLineDocument> AddLineAsync(this HttpClient client, string productId, string uom = "EA", int qty = 1)
    {
        using HttpResponseMessage response = await client.PostAsJsonAsync(CartLines, new { productId, uom, qty }, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return await response.ReadAsync<CartLineDocument>();
    }

    /// <summary>Submits the cart with a key and a body.</summary>
    public static async Task<HttpResponseMessage> SubmitAsync(this HttpClient client, string? key, object body)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, Orders) { Content = JsonContent.Create(body) };
        if (key is not null)
        {
            request.Headers.Add("Idempotency-Key", key);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>Submits the cart and checks it was accepted.</summary>
    public static async Task<OrderSubmittedDocument> SubmitOkAsync(this HttpClient client, string key, object body)
    {
        using HttpResponseMessage response = await client.SubmitAsync(key, body);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        return await response.ReadAsync<OrderSubmittedDocument>();
    }

    /// <summary>Reads one order and checks it was found.</summary>
    public static async Task<OrderDocument> GetOrderAsync(this HttpClient client, string webOrderNumber)
    {
        using HttpResponseMessage response = await client.GetAsync(new Uri($"/api/v1/orders/{webOrderNumber}", UriKind.Relative), TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.ReadAsync<OrderDocument>();
    }

    /// <summary>
    /// Polls the order until it reaches the status, since the background dispatcher moves it on after the 202.
    /// Fails the test with the last status when the timeout passes.
    /// </summary>
    public static async Task<OrderDocument> WaitForOrderAsync(this HttpClient client, string webOrderNumber, string status, TimeSpan? timeout = null)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow + (timeout ?? TimeSpan.FromSeconds(10));
        OrderDocument order = await client.GetOrderAsync(webOrderNumber);
        while (order.Status != status && DateTimeOffset.UtcNow < deadline)
        {
            await Task.Delay(25, TestContext.Current.CancellationToken);
            order = await client.GetOrderAsync(webOrderNumber);
        }

        order.Status.ShouldBe(status, $"order {webOrderNumber} did not reach {status} in time");
        return order;
    }
}
