using System.Net;
using System.Net.Http.Json;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.Configurator;

public sealed class ConfiguratorTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Uri Schema = new("/api/v1/configurator/entry-door/schema", UriKind.Relative);
    private static readonly Uri Validate = new("/api/v1/configurator/entry-door/validate", UriKind.Relative);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<HttpClient> ClientAsync(string? email)
    {
        factory.ErpDown = false;
        HttpClient client = factory.CreateClient();
        if (email is null)
        {
            await client.PrimeAntiForgeryAsync();
        }
        else
        {
            using HttpResponseMessage signIn = await client.SignInAsync(email);
            signIn.StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        return client;
    }

    private static async Task<ConfigurationResultDocument> ValidateOkAsync(HttpClient client, object body)
    {
        using HttpResponseMessage response = await client.PostAsJsonAsync(Validate, body, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.ReadAsync<ConfigurationResultDocument>();
    }

    [Fact]
    public async Task The_schema_lists_options_rules_and_constants_for_anonymous_callers()
    {
        using HttpClient client = await ClientAsync(null);

        using HttpResponseMessage response = await client.GetAsync(Schema, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        ConfiguratorSchemaDocument schema = await response.ReadAsync<ConfiguratorSchemaDocument>();
        schema.Model.ShouldBe("entry-door");
        schema.BaseProductId.ShouldBe("ENTRY-DOOR-SYS");
        schema.Options.Count.ShouldBe(15);
        schema.Options.Single(option => option.Id == "material").DefaultValue.ShouldBe("steel");
        schema.Rules.Select(rule => rule.Kind).Distinct().Order().ShouldBe(["adder", "derived", "excludes", "requires"]);
        schema.Constants["jambAllowanceIn"].ShouldBe(2.0m);
    }

    [Fact]
    public async Task An_unknown_model_is_404_for_schema_and_validate()
    {
        using HttpClient client = await ClientAsync(null);

        using HttpResponseMessage schema = await client.GetAsync(new Uri("/api/v1/configurator/nope/schema", UriKind.Relative), Ct);
        using HttpResponseMessage validate = await client.PostAsJsonAsync(new Uri("/api/v1/configurator/nope/validate", UriKind.Relative), new { selections = new { } }, Ct);

        schema.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        validate.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await schema.ReadProblemAsync();
        await validate.ReadProblemAsync();
    }

    [Fact]
    public async Task Signed_out_validation_returns_derived_values_and_no_price()
    {
        using HttpClient client = await ClientAsync(null);

        ConfigurationResultDocument result = await ValidateOkAsync(client, new { selections = new { } });

        result.Valid.ShouldBeTrue();
        result.Violations.ShouldBeEmpty();
        result.Price.ShouldBeNull();
        result.LeadTimeDays.ShouldBe(10);
        result.Derived["unitWidthIn"].ShouldBe("38");
        result.Derived["slabSku"].ShouldBe("SLAB-ST-36-80");
        result.Bom.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task A_signed_in_buyer_gets_the_price_composed_from_the_ERP_base_and_the_adders()
    {
        using HttpClient client = await ClientAsync("buyer@hometown.demo");

        ConfigurationResultDocument plain = await ValidateOkAsync(client, new { selections = new { } });
        ConfigurationResultDocument fiberglass = await ValidateOkAsync(client, new { selections = new { material = "fiberglass", finish = "stained" } });

        ConfiguredPriceDocument price = plain.Price.ShouldNotBeNull();
        price.Base.ShouldBe(689.00m);
        price.ContractAdjustment.ShouldBe(-55.00m);
        price.Total.ShouldBe(634.00m);
        price.Source.ShouldBe("live");
        price.Currency.ShouldBe("USD");
        fiberglass.Price.ShouldNotBeNull().Adders.Select(adder => adder.RuleId).ShouldBe(["AD-MATERIAL", "AD-FINISH"]);
        fiberglass.Price.Total.ShouldBe(634.00m + 180.00m + 160.00m);
    }

    [Fact]
    public async Task Another_customer_gets_their_own_base()
    {
        using HttpClient client = await ClientAsync("buyer@lakeside.demo");

        ConfigurationResultDocument result = await ValidateOkAsync(client, new { selections = new { } });

        result.Price.ShouldNotBeNull().Total.ShouldBe(606.00m);
    }

    [Fact]
    public async Task The_ops_user_has_no_customer_and_gets_no_price()
    {
        using HttpClient client = await ClientAsync("ops@northwoods.demo");

        ConfigurationResultDocument result = await ValidateOkAsync(client, new { selections = new { } });

        result.Price.ShouldBeNull();
    }

    [Fact]
    public async Task Violations_are_reported_with_the_rule_and_options()
    {
        using HttpClient client = await ClientAsync(null);

        ConfigurationResultDocument result = await ValidateOkAsync(client, new { selections = new { finish = "stained" } });

        result.Valid.ShouldBeFalse();
        ViolationDocument violation = result.Violations.ShouldHaveSingleItem();
        violation.RuleId.ShouldBe("EX-STAIN-STEEL");
        violation.OptionIds.ShouldBe(["material", "finish"], ignoreOrder: true);
    }

    [Fact]
    public async Task A_cached_base_price_is_served_stale_and_without_a_cache_the_price_block_is_omitted()
    {
        using HttpClient client = await ClientAsync("buyer@hometown.demo");
        ConfigurationResultDocument live = await ValidateOkAsync(client, new { selections = new { }, qty = 3 });
        factory.ErpDown = true;
        try
        {
            ConfigurationResultDocument stale = await ValidateOkAsync(client, new { selections = new { }, qty = 3 });
            ConfigurationResultDocument uncached = await ValidateOkAsync(client, new { selections = new { }, qty = 4 });

            stale.Price.ShouldNotBeNull().Source.ShouldBe("stale");
            stale.Price.AsOf.ShouldBe(live.Price.ShouldNotBeNull().AsOf);
            uncached.Price.ShouldBeNull();
            uncached.Valid.ShouldBeTrue();
        }
        finally
        {
            factory.ErpDown = false;
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10000)]
    public async Task A_quantity_out_of_range_is_a_validation_problem(int qty)
    {
        using HttpClient client = await ClientAsync(null);

        using HttpResponseMessage response = await client.PostAsJsonAsync(Validate, new { selections = new { }, qty }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadProblemAsync()).Errors.ShouldNotBeNull().ShouldContainKey("qty");
    }

    [Fact]
    public async Task Missing_selections_is_a_validation_problem()
    {
        using HttpClient client = await ClientAsync(null);

        using HttpResponseMessage response = await client.PostAsJsonAsync(Validate, new { qty = 1 }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadProblemAsync()).Errors.ShouldNotBeNull().ShouldContainKey("selections");
    }
}
