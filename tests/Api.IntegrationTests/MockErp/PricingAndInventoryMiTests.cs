using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.MockErp;

public sealed class PricingAndInventoryMiTests(MockErpFactory factory) : IClassFixture<MockErpFactory>
{
    private const string Pricing = "MockPricingMI";
    private const string Inventory = "MockInventoryMI";

    private Task<HttpClient> ClientAsync() => factory.CreateAuthorizedClientAsync();

    [Fact]
    public async Task Customers_pay_different_prices_for_the_same_item()
    {
        using HttpClient client = await ClientAsync();

        ExecuteEnvelopeDocument hometown = await client.ExecuteAsync(Pricing, "MockGetPrice", ("CUNO", "HOMETOWN"), ("ITNO", "ENTRY-DOOR-SYS"));
        ExecuteEnvelopeDocument lakeside = await client.ExecuteAsync(Pricing, "MockGetPrice", ("CUNO", "LAKESIDE"), ("ITNO", "ENTRY-DOOR-SYS"));

        hometown.Record["SAPR"].ShouldBe("634.00");
        lakeside.Record["SAPR"].ShouldBe("606.00");
        hometown.Record["MockListPrice"].ShouldBe("689.00");
        hometown.Record["CUCD"].ShouldBe("USD");
        hometown.Record["ALUN"].ShouldBe("EA");
        hometown.Record["ORQT"].ShouldBe("1");
        hometown.Record["LNAM"].ShouldBe("634.00");
        hometown.Record["CONO"].ShouldBe("1");
    }

    [Fact]
    public async Task Pack_prices_scale_by_the_unit_factor_and_the_extended_amount_by_quantity()
    {
        using HttpClient client = await ClientAsync();

        ExecuteEnvelopeDocument each = await client.ExecuteAsync(Pricing, "MockGetPrice", ("CUNO", "HOMETOWN"), ("ITNO", "LAP-8-PINE"), ("ORQT", "3"));
        ExecuteEnvelopeDocument pack = await client.ExecuteAsync(Pricing, "MockGetPrice", ("CUNO", "HOMETOWN"), ("ITNO", "LAP-8-PINE"), ("ALUN", "PK"), ("ORQT", "3"), ("WHLO", "MN1"));

        each.Record["SAPR"].ShouldBe("16.93");
        each.Record["LNAM"].ShouldBe("50.79");
        pack.Record["SAPR"].ShouldBe("33.86");
        pack.Record["LNAM"].ShouldBe("101.58");
        pack.Record["MockListPrice"].ShouldBe("36.80");
        pack.Record["ALUN"].ShouldBe("PK");
    }

    [Theory]
    [InlineData("CUNO", "MISSING_FIELD", "CUNO")]
    [InlineData("ITNO", "MISSING_FIELD", "ITNO")]
    public async Task A_missing_mandatory_field_is_named_in_the_error(string omitted, string code, string field)
    {
        using HttpClient client = await ClientAsync();
        List<(string, string)> inputs = [("CUNO", "HOMETOWN"), ("ITNO", "LAP-8-PINE")];
        inputs.RemoveAll(input => input.Item1 == omitted);

        ExecuteEnvelopeDocument envelope = await client.ExecuteAsync(Pricing, "MockGetPrice", [.. inputs]);

        envelope.NrOfFailedTransactions.ShouldBe(1);
        envelope.Single.ErrorCode.ShouldBe(code);
        envelope.Single.ErrorField.ShouldBe(field);
    }

    [Fact]
    public async Task An_unknown_item_is_reported_against_ITNO()
    {
        using HttpClient client = await ClientAsync();

        ExecuteEnvelopeDocument envelope = await client.ExecuteAsync(Pricing, "MockGetPrice", ("CUNO", "HOMETOWN"), ("ITNO", "NOPE"));

        envelope.Single.ErrorCode.ShouldBe("UNKNOWN_ITEM");
        envelope.Single.ErrorField.ShouldBe("ITNO");
    }

    [Fact]
    public async Task An_unknown_customer_is_reported_against_CUNO()
    {
        using HttpClient client = await ClientAsync();

        ExecuteEnvelopeDocument envelope = await client.ExecuteAsync(Pricing, "MockGetPrice", ("CUNO", "NOBODY"), ("ITNO", "LAP-8-PINE"));

        envelope.Single.ErrorCode.ShouldBe("UNKNOWN_CUSTOMER");
        envelope.Single.ErrorField.ShouldBe("CUNO");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("10000")]
    [InlineData("-3")]
    [InlineData("2.5")]
    [InlineData("many")]
    public async Task A_quantity_that_is_not_a_whole_number_from_1_to_9999_is_rejected(string orqt)
    {
        using HttpClient client = await ClientAsync();

        ExecuteEnvelopeDocument envelope = await client.ExecuteAsync(Pricing, "MockGetPrice", ("CUNO", "HOMETOWN"), ("ITNO", "LAP-8-PINE"), ("ORQT", orqt));

        envelope.Single.ErrorCode.ShouldBe("MISSING_FIELD");
        envelope.Single.ErrorField.ShouldBe("ORQT");
        envelope.Single.ErrorMessage.ShouldNotBeNull().ShouldContain("1 to 9999");
    }

    [Fact]
    public async Task A_unit_the_item_does_not_sell_is_reported_against_ALUN()
    {
        using HttpClient client = await ClientAsync();

        ExecuteEnvelopeDocument envelope = await client.ExecuteAsync(Pricing, "MockGetPrice", ("CUNO", "HOMETOWN"), ("ITNO", "ENTRY-DOOR-SYS"), ("ALUN", "CT"));

        envelope.Single.ErrorCode.ShouldBe("UNKNOWN_ITEM");
        envelope.Single.ErrorField.ShouldBe("ALUN");
    }

    [Fact]
    public async Task Price_breaks_come_back_in_ascending_quantity_order()
    {
        using HttpClient client = await ClientAsync();

        ExecuteEnvelopeDocument envelope = await client.ExecuteAsync(Pricing, "MockLstPriceBreak", ("CUNO", "LAKESIDE"), ("ITNO", "LAP-8-PINE"));

        envelope.Single.Records.Select(record => record["ORQT"]).ShouldBe(["6", "24", "96"]);
        envelope.Single.Records.Select(record => record["SAPR"]).ShouldBe(["15.87", "15.38", "14.73"]);
        envelope.Single.Records.ShouldAllBe(record => record["ITNO"] == "LAP-8-PINE" && record["ALUN"] == "EA");
    }

    [Fact]
    public async Task Price_break_quantities_are_rounded_up_into_the_requested_unit_and_prices_scale()
    {
        using HttpClient client = await ClientAsync();

        ExecuteEnvelopeDocument carton = await client.ExecuteAsync(Pricing, "MockLstPriceBreak", ("CUNO", "LAKESIDE"), ("ITNO", "LAP-8-PINE"), ("ALUN", "CT"));

        carton.Single.Records.Select(record => record["ORQT"]).ShouldBe(["1", "2", "8"]);
        carton.Single.Records.Select(record => record["SAPR"]).ShouldBe(["190.44", "184.56", "176.76"]);
    }

    [Fact]
    public async Task An_item_without_breaks_returns_an_empty_success()
    {
        using HttpClient client = await ClientAsync();

        ExecuteEnvelopeDocument envelope = await client.ExecuteAsync(Pricing, "MockLstPriceBreak", ("CUNO", "HOMETOWN"), ("ITNO", "ENTRY-DOOR-SYS"));

        envelope.NrOfSuccessfullTransactions.ShouldBe(1);
        envelope.Single.Records.ShouldBeEmpty();
    }

    [Fact]
    public async Task Price_breaks_report_unknown_customers_and_items()
    {
        using HttpClient client = await ClientAsync();

        (await client.ExecuteAsync(Pricing, "MockLstPriceBreak", ("CUNO", "NOBODY"), ("ITNO", "LAP-8-PINE"))).Single.ErrorCode.ShouldBe("UNKNOWN_CUSTOMER");
        (await client.ExecuteAsync(Pricing, "MockLstPriceBreak", ("CUNO", "HOMETOWN"), ("ITNO", "NOPE"))).Single.ErrorCode.ShouldBe("UNKNOWN_ITEM");
        (await client.ExecuteAsync(Pricing, "MockLstPriceBreak", ("ITNO", "LAP-8-PINE"))).Single.ErrorField.ShouldBe("CUNO");
    }

    [Fact]
    public async Task A_stocked_item_has_one_availability_record_per_warehouse()
    {
        using HttpClient client = await ClientAsync();

        ExecuteEnvelopeDocument envelope = await client.ExecuteAsync(Inventory, "MockGetAvailability", ("ITNO", "LAP-8-PINE"));

        envelope.Single.Records.Select(record => record["WHLO"]).ShouldBe(["WI1", "MN1", "PA1"]);
        envelope.Single.Records.Select(record => record["MockAvailableQty"]).ShouldBe(["173", "46", "99"]);
        envelope.Single.Records.ShouldAllBe(record => record["ALUN"] == "EA" && record["ITNO"] == "LAP-8-PINE");
    }

    [Fact]
    public async Task An_out_of_stock_item_reports_zero_in_every_warehouse()
    {
        using HttpClient client = await ClientAsync();

        ExecuteEnvelopeDocument envelope = await client.ExecuteAsync(Inventory, "MockGetAvailability", ("ITNO", "DR-FG-32-80-HL"));

        envelope.Single.Records.Count.ShouldBe(3);
        envelope.Single.Records.ShouldAllBe(record => record["MockAvailableQty"] == "0");
    }

    [Fact]
    public async Task A_made_to_order_item_has_no_availability_records()
    {
        using HttpClient client = await ClientAsync();

        ExecuteEnvelopeDocument envelope = await client.ExecuteAsync(Inventory, "MockGetAvailability", ("ITNO", "ENTRY-DOOR-SYS"));

        envelope.NrOfSuccessfullTransactions.ShouldBe(1);
        envelope.Single.Records.ShouldBeEmpty();
    }

    [Fact]
    public async Task Availability_answers_for_unknown_items_and_missing_input()
    {
        using HttpClient client = await ClientAsync();

        (await client.ExecuteAsync(Inventory, "MockGetAvailability", ("ITNO", "NOPE"))).Single.ErrorCode.ShouldBe("UNKNOWN_ITEM");
        (await client.ExecuteAsync(Inventory, "MockGetAvailability")).Single.ErrorCode.ShouldBe("MISSING_FIELD");
    }

    [Fact]
    public async Task The_warehouse_filter_narrows_the_records_and_rejects_unknown_warehouses()
    {
        using HttpClient client = await ClientAsync();

        ExecuteEnvelopeDocument one = await client.ExecuteAsync(Inventory, "MockGetAvailability", ("ITNO", "LAP-8-PINE"), ("WHLO", "MN1"));
        ExecuteEnvelopeDocument unknown = await client.ExecuteAsync(Inventory, "MockGetAvailability", ("ITNO", "LAP-8-PINE"), ("WHLO", "ZZ9"));

        one.Record["WHLO"].ShouldBe("MN1");
        one.Record["MockAvailableQty"].ShouldBe("46");
        unknown.Single.ErrorCode.ShouldBe("NOT_FOUND");
        unknown.Single.ErrorField.ShouldBe("WHLO");
    }
}
