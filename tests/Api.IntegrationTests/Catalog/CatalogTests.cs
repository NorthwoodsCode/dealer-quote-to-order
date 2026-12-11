using System.Net;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Catalog;

public sealed class CatalogTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<ProductPageDocument> ListAsync(string query)
    {
        using HttpClient client = factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync(new Uri("/api/v1/products" + query, UriKind.Relative), Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.ReadAsync<ProductPageDocument>();
    }

    [Fact]
    public async Task The_default_page_has_24_products_ordered_by_name_and_reports_the_total()
    {
        ProductPageDocument page = await ListAsync(string.Empty);

        page.Page.ShouldBe(1);
        page.PageSize.ShouldBe(24);
        page.Total.ShouldBe(61);
        page.Items.Count.ShouldBe(24);
        page.Items.Select(product => product.Name).ShouldBe(page.Items.Select(product => product.Name).Order(StringComparer.Ordinal).ToList());
    }

    [Fact]
    public async Task Pages_do_not_overlap_and_the_last_page_is_short()
    {
        ProductPageDocument first = await ListAsync("?page=1&pageSize=30");
        ProductPageDocument third = await ListAsync("?page=3&pageSize=30");
        ProductPageDocument second = await ListAsync("?page=2&pageSize=30");

        first.Items.Count.ShouldBe(30);
        second.Items.Count.ShouldBe(30);
        third.Items.Count.ShouldBe(1);
        first.Items.Select(product => product.Id).Intersect(second.Items.Select(product => product.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Search_is_a_case_insensitive_contains_over_id_name_and_description()
    {
        ProductPageDocument lower = await ListAsync("?q=lap-8");
        ProductPageDocument upper = await ListAsync("?q=LAP-8");
        ProductPageDocument byName = await ListAsync("?q=steel%20entry");
        ProductPageDocument byDescription = await ListAsync("?q=made-to-order");

        lower.Items.Select(product => product.Id).ShouldBe(upper.Items.Select(product => product.Id));
        lower.Items.ShouldAllBe(product => product.Id.StartsWith("LAP-8", StringComparison.Ordinal));
        lower.Total.ShouldBeGreaterThan(0);
        byName.Items.ShouldAllBe(product => product.Name.Contains("Steel Entry", StringComparison.OrdinalIgnoreCase));
        byDescription.Items.ShouldContain(product => product.Id == "ENTRY-DOOR-SYS");
    }

    [Fact]
    public async Task Search_treats_percent_and_underscore_literally()
    {
        (await ListAsync("?q=%25")).Total.ShouldBe(0);
        (await ListAsync("?q=_")).Total.ShouldBe(0);
    }

    [Fact]
    public async Task The_category_filter_uses_the_camel_case_wire_name()
    {
        ProductPageDocument doors = await ListAsync("?category=entryDoors");

        doors.Total.ShouldBe(9);
        doors.Items.ShouldAllBe(product => product.Category == "entryDoors");
    }

    [Theory]
    [InlineData("?page=0")]
    [InlineData("?pageSize=0")]
    [InlineData("?pageSize=101")]
    [InlineData("?category=windows")]
    [InlineData("?category=1")]
    public async Task Bad_paging_or_category_is_a_validation_problem(string query)
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(new Uri("/api/v1/products" + query, UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadProblemAsync()).Errors.ShouldNotBeNull().ShouldNotBeEmpty();
    }

    [Fact]
    public async Task A_query_longer_than_100_characters_is_rejected()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(new Uri("/api/v1/products?q=" + new string('a', 101), UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadProblemAsync()).Errors.ShouldNotBeNull().ShouldContainKey("q");
    }

    [Fact]
    public async Task A_non_numeric_page_is_a_bad_request()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(new Uri("/api/v1/products?page=abc", UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task One_product_comes_back_with_units_and_no_prices()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(new Uri("/api/v1/products/LAP-8-PINE", UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        ProductDocument product = await response.ReadAsync<ProductDocument>();
        product.Category.ShouldBe("siding");
        product.Units.Select(unit => (unit.Uom, unit.Factor)).ShouldBe([("EA", 1), ("PK", 2), ("CT", 12)]);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldNotContain("price", Case.Insensitive);
    }

    [Fact]
    public async Task The_configurable_product_names_its_model()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(new Uri("/api/v1/products/ENTRY-DOOR-SYS", UriKind.Relative), Ct);

        ProductDocument product = await response.ReadAsync<ProductDocument>();
        product.IsConfigurable.ShouldBeTrue();
        product.ConfiguratorModel.ShouldBe("entry-door");
    }

    [Fact]
    public async Task An_unknown_product_is_a_404_problem()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(new Uri("/api/v1/products/NOPE", UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await response.ReadProblemAsync();
    }
}
