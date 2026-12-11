using System.Net;
using System.Net.Http.Json;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Carts;

public sealed class CartTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Uri Cart = new("/api/v1/carts/current", UriKind.Relative);
    private static readonly Uri Lines = new("/api/v1/carts/current/cartlines", UriKind.Relative);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Uri LineUri(Guid id) => new($"/api/v1/carts/current/cartlines/{id}", UriKind.Relative);

    private static object Add(string productId, string uom = "EA", int qty = 1, object? configuration = null) =>
        new { productId, uom, qty, configuration };

    private static object Door(object selections) => new { model = "entry-door", selections };

    private async Task<HttpClient> BuyerAsync(string email = "buyer@hometown.demo")
    {
        factory.ErpDown = false;
        HttpClient client = factory.CreateClient();
        using HttpResponseMessage signIn = await client.SignInAsync(email);
        signIn.StatusCode.ShouldBe(HttpStatusCode.Created);
        CartDocument cart = await GetCartAsync(client);
        foreach (CartLineDocument line in cart.Lines)
        {
            using HttpResponseMessage removed = await client.DeleteAsync(LineUri(line.Id), Ct);
            removed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        return client;
    }

    private static async Task<CartDocument> GetCartAsync(HttpClient client)
    {
        using HttpResponseMessage response = await client.GetAsync(Cart, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.ReadAsync<CartDocument>();
    }

    private static async Task<CartLineDocument> AddOkAsync(HttpClient client, object body)
    {
        using HttpResponseMessage response = await client.PostAsJsonAsync(Lines, body, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        CartLineDocument line = await response.ReadAsync<CartLineDocument>();
        response.Headers.Location.ShouldNotBeNull().ToString().ShouldBe($"/api/v1/carts/current/cartlines/{line.Id}");
        return line;
    }

    private static Task<HttpResponseMessage> PatchAsync(HttpClient client, Guid id, object body) =>
        client.SendAsync(new HttpRequestMessage(HttpMethod.Patch, LineUri(id)) { Content = JsonContent.Create(body) }, Ct);

    [Fact]
    public async Task Signed_out_calls_to_every_cart_route_are_unauthorized()
    {
        using HttpClient client = factory.CreateClient();
        await client.PrimeAntiForgeryAsync();
        Guid id = Guid.NewGuid();

        using HttpResponseMessage get = await client.GetAsync(Cart, Ct);
        using HttpResponseMessage post = await client.PostAsJsonAsync(Lines, Add("LAP-8-PINE"), Ct);
        using HttpResponseMessage patch = await PatchAsync(client, id, new { qty = 2 });
        using HttpResponseMessage delete = await client.DeleteAsync(LineUri(id), Ct);

        foreach (HttpResponseMessage response in new[] { get, post, patch, delete })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            await response.ReadProblemAsync();
        }
    }

    [Fact]
    public async Task The_ops_user_has_no_customer_and_is_forbidden_on_every_cart_route()
    {
        using HttpClient client = factory.CreateClient();
        using HttpResponseMessage signIn = await client.SignInAsync("ops@northwoods.demo");
        signIn.StatusCode.ShouldBe(HttpStatusCode.Created);
        Guid id = Guid.NewGuid();

        using HttpResponseMessage get = await client.GetAsync(Cart, Ct);
        using HttpResponseMessage post = await client.PostAsJsonAsync(Lines, Add("LAP-8-PINE"), Ct);
        using HttpResponseMessage patch = await PatchAsync(client, id, new { qty = 2 });
        using HttpResponseMessage delete = await client.DeleteAsync(LineUri(id), Ct);

        foreach (HttpResponseMessage response in new[] { get, post, patch, delete })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            await response.ReadProblemAsync();
        }
    }

    [Fact]
    public async Task The_cart_is_created_empty_with_the_customers_default_ship_to()
    {
        using HttpClient client = await BuyerAsync();

        CartDocument cart = await GetCartAsync(client);
        using HttpResponseMessage session = await client.GetAsync(new Uri("/api/v1/sessions/current", UriKind.Relative), Ct);
        SessionDocument current = await session.ReadAsync<SessionDocument>();

        cart.CustomerId.ShouldBe("HOMETOWN");
        cart.ShipToId.ShouldBe(current.ShipTo.ShouldNotBeNull().Id);
        cart.Currency.ShouldBe("USD");
        cart.Lines.ShouldBeEmpty();
        cart.Subtotal.ShouldBe(0m);
        cart.PriceAsOf.ShouldBeNull();
    }

    [Fact]
    public async Task A_plain_line_is_added_priced_and_merged_with_the_same_product_and_unit()
    {
        using HttpClient client = await BuyerAsync();

        CartLineDocument first = await AddOkAsync(client, Add("LAP-8-PINE", "EA", 3));
        CartLineDocument merged = await AddOkAsync(client, Add("LAP-8-PINE", "EA", 2));
        CartLineDocument pack = await AddOkAsync(client, Add("LAP-8-PINE", "PK", 1));

        first.UnitPrice.ShouldBe(16.93m);
        first.ExtendedPrice.ShouldBe(50.79m);
        first.PriceSource.ShouldBe("live");
        first.ProductName.ShouldNotBeNullOrWhiteSpace();
        merged.Id.ShouldBe(first.Id);
        merged.Qty.ShouldBe(5);
        pack.Id.ShouldNotBe(first.Id);
        pack.UnitPrice.ShouldBe(33.86m);
        CartDocument cart = await GetCartAsync(client);
        cart.Lines.Select(line => (line.Uom, line.Qty)).ShouldBe([("EA", 5), ("PK", 1)]);
        cart.Subtotal.ShouldBe(84.65m + 33.86m);
        cart.PriceAsOf.ShouldNotBeNull();
    }

    [Fact]
    public async Task A_configured_line_is_priced_as_the_ERP_base_plus_the_adders_and_never_merges()
    {
        using HttpClient client = await BuyerAsync();
        object fiberglass = Door(new { material = "fiberglass" });

        CartLineDocument first = await AddOkAsync(client, Add("ENTRY-DOOR-SYS", "EA", 2, fiberglass));
        CartLineDocument second = await AddOkAsync(client, Add("ENTRY-DOOR-SYS", "EA", 1, fiberglass));

        first.Configuration.ShouldNotBeNull().Model.ShouldBe("entry-door");
        first.Configuration.AdderTotal.ShouldBe(180.00m);
        first.Configuration.Selections["material"].ShouldBe("fiberglass");
        first.Configuration.Derived["slabSku"].ShouldBe("SLAB-FG-36-80");
        first.Configuration.LeadTimeDays.ShouldBe(10);
        first.UnitPrice.ShouldBe(814.00m);
        first.ExtendedPrice.ShouldBe(1628.00m);
        second.Id.ShouldNotBe(first.Id);
        (await GetCartAsync(client)).Lines.Count.ShouldBe(2);
    }

    [Fact]
    public async Task A_configuration_with_violations_is_rejected_with_the_messages()
    {
        using HttpClient client = await BuyerAsync();

        using HttpResponseMessage response = await client.PostAsJsonAsync(Lines, Add("ENTRY-DOOR-SYS", "EA", 1, Door(new { finish = "stained" })), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        string[] messages = (await response.ReadProblemAsync()).Errors.ShouldNotBeNull()["configuration"];
        messages.ShouldContain("A stained finish is only available on fiberglass.");
    }

    [Fact]
    public async Task A_configurable_product_needs_a_configuration_and_a_plain_one_must_not_have_one()
    {
        using HttpClient client = await BuyerAsync();

        using HttpResponseMessage missing = await client.PostAsJsonAsync(Lines, Add("ENTRY-DOOR-SYS"), Ct);
        using HttpResponseMessage unexpected = await client.PostAsJsonAsync(Lines, Add("LAP-8-PINE", "EA", 1, Door(new { })), Ct);
        using HttpResponseMessage wrongModel = await client.PostAsJsonAsync(Lines, Add("ENTRY-DOOR-SYS", "EA", 1, new { model = "window", selections = new { } }), Ct);

        foreach (HttpResponseMessage response in new[] { missing, unexpected, wrongModel })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await response.ReadProblemAsync()).Errors.ShouldNotBeNull().ShouldContainKey("configuration");
        }
    }

    [Fact]
    public async Task Bad_unit_and_quantity_are_validation_problems_and_an_unknown_product_is_404()
    {
        using HttpClient client = await BuyerAsync();

        using HttpResponseMessage badUnit = await client.PostAsJsonAsync(Lines, Add("ENTRY-DOOR-SYS", "CT", 1, Door(new { })), Ct);
        using HttpResponseMessage zero = await client.PostAsJsonAsync(Lines, Add("LAP-8-PINE", "EA", 0), Ct);
        using HttpResponseMessage huge = await client.PostAsJsonAsync(Lines, Add("LAP-8-PINE", "EA", 10000), Ct);
        using HttpResponseMessage unknown = await client.PostAsJsonAsync(Lines, Add("NOPE"), Ct);
        using HttpResponseMessage blank = await client.PostAsJsonAsync(Lines, new { uom = "EA", qty = 1 }, Ct);

        (await badUnit.ReadProblemAsync()).Errors.ShouldNotBeNull().ShouldContainKey("uom");
        (await zero.ReadProblemAsync()).Errors.ShouldNotBeNull().ShouldContainKey("qty");
        (await huge.ReadProblemAsync()).Errors.ShouldNotBeNull().ShouldContainKey("qty");
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await unknown.ReadProblemAsync();
        blank.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_quantity_change_returns_the_repriced_line()
    {
        using HttpClient client = await BuyerAsync();
        CartLineDocument line = await AddOkAsync(client, Add("LAP-8-PINE", "EA", 1));

        using HttpResponseMessage response = await PatchAsync(client, line.Id, new { qty = 10 });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        CartLineDocument updated = await response.ReadAsync<CartLineDocument>();
        updated.Qty.ShouldBe(10);
        updated.UnitPrice.ShouldBe(16.42m);
        (await GetCartAsync(client)).Lines.ShouldHaveSingleItem().Qty.ShouldBe(10);
    }

    [Fact]
    public async Task A_bad_quantity_or_line_id_on_patch_is_a_bad_request_and_an_unknown_line_is_404()
    {
        using HttpClient client = await BuyerAsync();
        CartLineDocument line = await AddOkAsync(client, Add("LAP-8-PINE"));

        using HttpResponseMessage badQty = await PatchAsync(client, line.Id, new { qty = 0 });
        using HttpResponseMessage unknown = await PatchAsync(client, Guid.NewGuid(), new { qty = 2 });
        using HttpResponseMessage badId = await client.SendAsync(
            new HttpRequestMessage(HttpMethod.Patch, new Uri("/api/v1/carts/current/cartlines/not-a-guid", UriKind.Relative)) { Content = JsonContent.Create(new { qty = 2 }) },
            Ct);

        badQty.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        badId.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Another_customers_line_is_404_for_patch_and_delete()
    {
        using HttpClient hometown = await BuyerAsync("buyer@hometown.demo");
        CartLineDocument line = await AddOkAsync(hometown, Add("LAP-8-PINE"));
        using HttpClient lakeside = await BuyerAsync("buyer@lakeside.demo");

        using HttpResponseMessage patch = await PatchAsync(lakeside, line.Id, new { qty = 5 });
        using HttpResponseMessage delete = await lakeside.DeleteAsync(LineUri(line.Id), Ct);

        patch.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        delete.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await GetCartAsync(hometown)).Lines.ShouldHaveSingleItem().Qty.ShouldBe(1);
    }

    [Fact]
    public async Task A_line_is_removed_once_and_then_is_404()
    {
        using HttpClient client = await BuyerAsync();
        CartLineDocument line = await AddOkAsync(client, Add("LAP-8-PINE"));

        using HttpResponseMessage first = await client.DeleteAsync(LineUri(line.Id), Ct);
        using HttpResponseMessage second = await client.DeleteAsync(LineUri(line.Id), Ct);

        first.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        second.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await GetCartAsync(client)).Lines.ShouldBeEmpty();
    }

    [Fact]
    public async Task With_the_ERP_down_cached_lines_are_stale_and_uncached_lines_are_unpriced_without_a_subtotal()
    {
        using HttpClient client = await BuyerAsync();
        CartLineDocument cached = await AddOkAsync(client, Add("LAP-8-PINE", "EA", 4));
        factory.ErpDown = true;
        try
        {
            using HttpResponseMessage add = await client.PostAsJsonAsync(Lines, Add("LAP-8-SLATE", "EA", 4), Ct);
            add.StatusCode.ShouldBe(HttpStatusCode.Created);
            CartLineDocument unpriced = await add.ReadAsync<CartLineDocument>();
            CartDocument cart = await GetCartAsync(client);

            unpriced.UnitPrice.ShouldBeNull();
            unpriced.PriceSource.ShouldBeNull();
            CartLineDocument stale = cart.Lines.Single(line => line.Id == cached.Id);
            stale.PriceSource.ShouldBe("stale");
            stale.UnitPrice.ShouldBe(cached.UnitPrice);
            cart.Subtotal.ShouldBeNull();
            cart.PriceAsOf.ShouldNotBeNull();
        }
        finally
        {
            factory.ErpDown = false;
        }
    }
}
