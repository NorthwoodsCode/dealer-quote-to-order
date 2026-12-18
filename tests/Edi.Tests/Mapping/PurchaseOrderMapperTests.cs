using DealerQuoteToOrder.Edi.Documents;
using DealerQuoteToOrder.Edi.Mapping;
using DealerQuoteToOrder.Edi.Partners;
using DealerQuoteToOrder.Edi.Tests.Support;

namespace DealerQuoteToOrder.Edi.Tests.Mapping;

public sealed class PurchaseOrderMapperTests
{
    private static PurchaseOrderLine850 Line(string buyerPart, decimal qty, string uom, decimal price, string number = "1") =>
        new(number, qty, uom, price, new Dictionary<string, string> { ["BP"] = buyerPart }, null);

    private static PurchaseOrder850 Order(string? shipTo, params PurchaseOrderLine850[] lines) =>
        new("00", "NE", "4500099999", "20261210", "20261217", null, shipTo, null, null, lines, lines.Length);

    private static MappedPurchaseOrder Map(PurchaseOrder850 order, PartnerProfile? profile = null, IContractPriceSource? prices = null) =>
        PurchaseOrderMapper.Map(order, profile ?? TestPartner.Profile, TestPartner.Items, prices ?? TestPartner.Prices, TestPartner.ShipTos, TestPartner.DefaultShipTo);

    private static MappedLine MapOne(PurchaseOrderLine850 line, PartnerProfile? profile = null) =>
        Map(Order("0007", line), profile).Lines.Single();

    [Fact]
    public void A_line_at_the_contract_price_is_accepted_as_ordered_with_no_variance()
    {
        MappedPurchaseOrder mapped = Map(Order("0007", Line("BB-778812", 24, "EA", 8.29m)));

        MappedLine line = mapped.Lines.Single();
        (line.Status, line.ProductId, line.ProductName, line.Uom, line.Qty).ShouldBe((LineStatus.Accepted, "TRIMBD-1X4-PN", "Trim Board 1x4 Pine", "EA", 24));
        (line.ContractUnitPrice, line.UnitPrice, line.VariancePercent, line.DollarImpact, line.WithinTolerance).ShouldBe((8.29m, 8.29m, 0m, 0m, true));
        mapped.Variances.ShouldBeEmpty();
        (mapped.AcknowledgmentType, mapped.Hold, mapped.CustomerId).ShouldBe(("AD", false, "BIGBOX"));
    }

    [Theory]
    [InlineData("01")]
    [InlineData("05")]
    public void A_purchase_order_whose_purpose_is_not_original_is_rejected_on_every_line_and_acknowledged_RJ(string purpose)
    {
        PurchaseOrder850 order = Order("0007", Line("BB-778812", 24, "EA", 8.29m), Line("BB-100233", 10, "CT", 96.00m, "2")) with { Purpose = purpose };

        MappedPurchaseOrder mapped = Map(order);

        mapped.AcknowledgmentType.ShouldBe("RJ");
        mapped.Lines.Count.ShouldBe(2);
        mapped.Lines.ShouldAllBe(line => line.Status == LineStatus.Rejected);
        mapped.Lines[0].Reason.ShouldNotBeNull().ShouldContain($"purpose code '{purpose}'");
        mapped.ShipToId.ShouldNotBeNull();
        mapped.Variances.ShouldBeEmpty();
    }

    [Fact]
    public void A_quantity_whose_unit_conversion_would_overflow_is_rejected_as_too_large()
    {
        MappedLine line = MapOne(Line("BB-400020", 400_000_000, "BX", 234.60m));

        line.Status.ShouldBe(LineStatus.Rejected);
        line.Reason.ShouldBe("quantity too large");
        line.Qty.ShouldBe(400_000_000);
    }

    [Fact]
    public void The_tolerance_is_compared_before_the_percentage_is_rounded()
    {
        FakePrices prices = new FakePrices().Add("TRIMBD-1X4-PN", 9.80m);

        MappedLine line = Map(Order("0007", Line("BB-778812", 1, "EA", 10.00m)), prices: prices).Lines.Single();

        line.VariancePercent.ShouldBe(2.04m);
        line.Status.ShouldBe(LineStatus.PriceChanged);
        line.UnitPrice.ShouldBe(9.80m);
    }

    [Fact]
    public void An_unknown_buyer_part_is_rejected_as_an_unknown_item()
    {
        MappedLine line = MapOne(Line("BB-000000", 5, "EA", 1m));

        (line.Status, line.Reason, line.ProductId, line.Uom).ShouldBe((LineStatus.Rejected, "unknown item", null, null));
        (line.Qty, line.PoQty, line.PoUom).ShouldBe((5, 5m, "EA"));
    }

    [Fact]
    public void A_line_with_no_BP_id_is_an_unknown_item()
    {
        PurchaseOrderLine850 line = new("1", 1, "EA", 1m, new Dictionary<string, string> { ["VP"] = "TRIMBD-1X4-PN" }, null);

        MapOne(line).Reason.ShouldBe("unknown item");
    }

    [Fact]
    public void A_cross_referenced_product_the_price_source_does_not_know_is_an_unknown_item()
    {
        FakePrices prices = new();

        Map(Order("0007", Line("BB-778812", 1, "EA", 1m)), prices: prices).Lines.Single().Reason.ShouldBe("unknown item");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2.5)]
    [InlineData(-3)]
    public void A_quantity_that_is_not_a_whole_number_above_zero_is_rejected(double qty)
    {
        MappedLine line = MapOne(Line("BB-778812", (decimal)qty, "EA", 8.29m));

        (line.Status, line.Reason).ShouldBe((LineStatus.Rejected, "quantity must be a whole number above zero"));
    }

    [Fact]
    public void An_unlisted_unit_is_the_identity_when_the_product_sells_it()
    {
        MappedLine line = MapOne(Line("BB-778813", 10, "PK", 23.12m));

        (line.Status, line.Uom, line.Qty, line.UnitPrice, line.Reason).ShouldBe((LineStatus.Accepted, "PK", 10, 23.12m, null));
    }

    [Fact]
    public void A_string_mapping_translates_the_unit_and_keeps_quantity_and_price()
    {
        MappedLine line = MapOne(Line("BB-100233", 10, "CA", 56.04m));

        (line.Status, line.Uom, line.Qty, line.UnitPrice).ShouldBe((LineStatus.Accepted, "CT", 10, 56.04m));
    }

    [Fact]
    public void The_PO_unit_is_trimmed_before_the_lookup()
    {
        MappedLine line = MapOne(Line("BB-100233", 10, " CA ", 56.04m));

        (line.Status, line.Uom).ShouldBe((LineStatus.Accepted, "CT"));
    }

    [Fact]
    public void A_unit_the_product_does_not_sell_is_rejected_naming_the_unit()
    {
        MappedLine line = MapOne(Line("BB-300500", 2, "PK", 408m));

        (line.Status, line.Reason, line.ProductId, line.Uom).ShouldBe((LineStatus.Rejected, "unit of measure 'PK' not sold", "DR-ST-36-80-6P", null));
    }

    [Fact]
    public void An_unknown_unit_is_rejected_naming_the_unit()
    {
        MappedLine line = MapOne(Line("BB-778812", 4, "ZZ", 8.29m));

        (line.Status, line.Reason, line.Qty, line.PoUom).ShouldBe((LineStatus.Rejected, "unit of measure 'ZZ' not sold", 4, "ZZ"));
    }

    [Fact]
    public void A_factor_mapping_converts_the_quantity_and_price_and_reports_a_quantity_change()
    {
        MappedPurchaseOrder mapped = Map(Order("0007", Line("BB-400020", 3, "BX", 234.60m)));

        MappedLine line = mapped.Lines.Single();
        (line.Status, line.Uom, line.Qty, line.UnitPrice, line.ContractUnitPrice).ShouldBe((LineStatus.QuantityChanged, "EA", 18, 39.10m, 39.10m));
        (line.PoQty, line.PoUom, line.PoUnitPrice).ShouldBe((3m, "BX", 234.60m));
        line.Reason.ShouldBe("3 BX converted to 18 EA (factor 6)");
        mapped.Variances.ShouldBeEmpty();
        mapped.AcknowledgmentType.ShouldBe("AC");
    }

    [Fact]
    public void A_converted_price_is_rounded_to_four_decimals_and_the_tiny_variance_is_accepted_at_the_PO_price()
    {
        MappedPurchaseOrder mapped = Map(Order("0007", Line("BB-400020", 3, "BX", 234.61m)));

        MappedLine line = mapped.Lines.Single();
        (line.Status, line.UnitPrice, line.VariancePercent, line.WithinTolerance).ShouldBe((LineStatus.QuantityChanged, 39.1017m, 0m, true));
        mapped.Variances.Single().Action.ShouldBe("accepted");
    }

    [Theory]
    [InlineData(VarianceActions.AcceptAtContract, LineStatus.PriceChanged, 39.10, "accepted at the contract price")]
    [InlineData(VarianceActions.RejectLine, LineStatus.Rejected, null, null)]
    [InlineData(VarianceActions.Hold, LineStatus.QuantityChanged, 42.00, "held for review")]
    public void A_converted_line_beyond_the_tolerance_follows_the_profile_action(string action, LineStatus status, double? accepted, string? tail)
    {
        MappedPurchaseOrder mapped = Map(Order("0007", Line("BB-400020", 3, "BX", 252.00m)), TestPartner.WithAction(action));

        MappedLine line = mapped.Lines.Single();
        (line.Status, line.Uom, line.Qty, line.UnitPrice).ShouldBe((status, "EA", 18, (decimal?)accepted));
        (line.ContractUnitPrice, line.VariancePercent).ShouldBe((39.10m, 7.42m));
        mapped.Variances.Single().ShouldBe(new LineVariance("1", "BB-400020", "LOCKSET-SATIN", 18, "EA", 42.00m, 39.10m, 7.42m, 52.20m, action, false));
        if (tail is null)
        {
            line.Reason.ShouldBe("price variance");
        }
        else
        {
            line.Reason!.ShouldContain("3 BX converted to 18 EA (factor 6)");
            line.Reason!.ShouldContain("price variance: PO 42.00 against contract 39.10 (7.42%)");
            line.Reason!.ShouldEndWith(tail);
        }

        mapped.Hold.ShouldBe(action == VarianceActions.Hold);
    }

    [Fact]
    public void A_factor_mapping_to_a_unit_the_product_does_not_sell_is_rejected_naming_the_target_unit()
    {
        PartnerProfile profile = TestPartner.Profile with { UnitOfMeasureMap = new Dictionary<string, UnitMapping> { ["BX"] = new("CT", 6) } };

        MappedLine line = MapOne(Line("BB-400020", 3, "BX", 234.60m), profile);

        (line.Status, line.Reason, line.Uom, line.Qty).ShouldBe((LineStatus.Rejected, "unit of measure 'CT' not sold", null, 3));
    }

    [Fact]
    public void A_factor_of_one_to_a_unit_the_product_does_not_sell_is_rejected_naming_the_target_unit()
    {
        PartnerProfile profile = TestPartner.Profile with { UnitOfMeasureMap = new Dictionary<string, UnitMapping> { ["BX"] = new("CT", 1) } };

        MapOne(Line("BB-400020", 3, "BX", 39.10m), profile).Reason.ShouldBe("unit of measure 'CT' not sold");
    }

    [Fact]
    public void A_price_inside_the_tolerance_is_accepted_at_the_PO_price_when_the_profile_acknowledges_the_PO_price()
    {
        MappedPurchaseOrder mapped = Map(Order("0007", Line("BB-200110", 60, "EA", 14.99m)));

        MappedLine line = mapped.Lines.Single();
        (line.Status, line.UnitPrice, line.ContractUnitPrice, line.VariancePercent, line.DollarImpact, line.WithinTolerance).ShouldBe((LineStatus.Accepted, 14.99m, 14.70m, 1.97m, 17.40m, true));
        mapped.Variances.Single().ShouldBe(new LineVariance("1", "BB-200110", "LAP-8-PINE", 60, "EA", 14.99m, 14.70m, 1.97m, 17.40m, "accepted", true));
        mapped.AcknowledgmentType.ShouldBe("AD");
    }

    [Fact]
    public void A_price_inside_the_tolerance_is_acknowledged_at_the_contract_price_when_the_profile_says_contract()
    {
        PartnerProfile profile = TestPartner.Profile with { WithinTolerancePrice = WithinTolerancePrices.Contract };

        MappedPurchaseOrder mapped = Map(Order("0007", Line("BB-200110", 60, "EA", 14.99m)), profile);

        MappedLine line = mapped.Lines.Single();
        (line.Status, line.UnitPrice, line.ContractUnitPrice, line.VariancePercent, line.DollarImpact, line.WithinTolerance).ShouldBe((LineStatus.PriceChanged, 14.70m, 14.70m, 1.97m, 17.40m, true));
        line.Reason.ShouldBe("price variance: PO 14.99 against contract 14.70 (1.97%); within tolerance, acknowledged at the contract price");
        mapped.Variances.Single().ShouldBe(new LineVariance("1", "BB-200110", "LAP-8-PINE", 60, "EA", 14.99m, 14.70m, 1.97m, 17.40m, "accepted", true));
        mapped.AcknowledgmentType.ShouldBe("AC");
    }

    [Fact]
    public void A_profile_that_leaves_withinTolerancePrice_out_acknowledges_the_contract_price()
    {
        MappedLine line = MapOne(Line("BB-200110", 60, "EA", 14.99m), TestPartner.Profile with { WithinTolerancePrice = null });

        (line.Status, line.UnitPrice, line.WithinTolerance).ShouldBe((LineStatus.PriceChanged, 14.70m, true));
    }

    [Fact]
    public void A_line_at_the_contract_price_under_contract_is_accepted_as_ordered_with_no_variance()
    {
        PartnerProfile profile = TestPartner.Profile with { WithinTolerancePrice = WithinTolerancePrices.Contract };

        MappedPurchaseOrder mapped = Map(Order("0007", Line("BB-778812", 24, "EA", 8.29m)), profile);

        MappedLine line = mapped.Lines.Single();
        (line.Status, line.UnitPrice, line.Reason, line.WithinTolerance).ShouldBe((LineStatus.Accepted, 8.29m, null, true));
        mapped.Variances.ShouldBeEmpty();
        mapped.AcknowledgmentType.ShouldBe("AD");
    }

    [Fact]
    public void A_price_below_the_contract_inside_the_tolerance_under_contract_is_raised_to_the_contract_price()
    {
        PartnerProfile profile = TestPartner.Profile with { WithinTolerancePrice = WithinTolerancePrices.Contract };

        MappedPurchaseOrder mapped = Map(Order("0007", Line("BB-200110", 60, "EA", 14.50m)), profile);

        MappedLine line = mapped.Lines.Single();
        (line.Status, line.UnitPrice, line.VariancePercent, line.DollarImpact, line.WithinTolerance).ShouldBe((LineStatus.PriceChanged, 14.70m, -1.36m, -12.00m, true));
        line.Reason.ShouldBe("price variance: PO 14.50 against contract 14.70 (-1.36%); within tolerance, acknowledged at the contract price");
        mapped.Variances.Single().Action.ShouldBe("accepted");
    }

    [Fact]
    public void A_converted_line_inside_the_tolerance_under_contract_names_both_changes()
    {
        PartnerProfile profile = TestPartner.Profile with { WithinTolerancePrice = WithinTolerancePrices.Contract };

        MappedLine line = MapOne(Line("BB-400020", 3, "BX", 237.00m), profile);

        (line.Status, line.Qty, line.Uom, line.UnitPrice, line.ContractUnitPrice, line.WithinTolerance).ShouldBe((LineStatus.PriceChanged, 18, "EA", 39.10m, 39.10m, true));
        line.Reason.ShouldBe("3 BX converted to 18 EA (factor 6); price variance: PO 39.50 against contract 39.10 (1.02%); within tolerance, acknowledged at the contract price");
    }

    [Fact]
    public void A_price_below_the_contract_has_a_negative_impact()
    {
        MappedLine line = MapOne(Line("BB-200110", 60, "EA", 14.50m));

        (line.VariancePercent, line.DollarImpact).ShouldBe((-1.36m, -12.00m));
    }

    [Fact]
    public void Beyond_tolerance_accept_at_contract_changes_the_price_and_records_the_dollar_impact()
    {
        MappedPurchaseOrder mapped = Map(Order("0007", Line("BB-200110", 60, "EA", 15.64m)));

        MappedLine line = mapped.Lines.Single();
        (line.Status, line.UnitPrice, line.VariancePercent, line.DollarImpact, line.WithinTolerance).ShouldBe((LineStatus.PriceChanged, 14.70m, 6.39m, 56.40m, false));
        line.Reason!.ShouldContain("accepted at the contract price");
        mapped.Variances.Single().Action.ShouldBe("accept-at-contract");
        (mapped.AcknowledgmentType, mapped.Hold).ShouldBe(("AC", false));
    }

    [Fact]
    public void Beyond_tolerance_reject_line_rejects_the_line_but_keeps_the_variance_row()
    {
        PartnerProfile profile = TestPartner.WithAction(VarianceActions.RejectLine);

        MappedPurchaseOrder mapped = Map(Order("0007", Line("BB-200110", 60, "EA", 15.64m), Line("BB-200160", 1, "EA", 19.47m, "2")), profile);

        (mapped.Lines[0].Status, mapped.Lines[0].Reason, mapped.Lines[0].UnitPrice).ShouldBe((LineStatus.Rejected, "price variance", null));
        mapped.Variances.Single().Action.ShouldBe("reject-line");
        mapped.OrderLines.Select(line => line.PoLineNumber).ShouldBe(["2"]);
        mapped.AcknowledgmentType.ShouldBe("AC");
    }

    [Fact]
    public void Beyond_tolerance_hold_holds_the_whole_order()
    {
        PartnerProfile profile = TestPartner.WithAction(VarianceActions.Hold);

        MappedPurchaseOrder mapped = Map(Order("0007", Line("BB-200110", 60, "EA", 15.64m)), profile);

        mapped.Hold.ShouldBeTrue();
        mapped.Variances.Single().Action.ShouldBe("hold");
        mapped.Lines.Single().Reason!.ShouldContain("held for review");
    }

    [Fact]
    public void A_tolerance_of_zero_makes_every_difference_a_variance()
    {
        MappedLine line = MapOne(Line("BB-200110", 60, "EA", 14.71m), TestPartner.WithAction(VarianceActions.AcceptAtContract, 0m));

        line.Status.ShouldBe(LineStatus.PriceChanged);
    }

    [Fact]
    public void Variance_and_impact_are_rounded_to_two_decimals()
    {
        FakePrices prices = new FakePrices().Add("TRIMBD-1X4-PN", 7m);

        MappedLine line = Map(Order("0007", Line("BB-778812", 3, "EA", 7.1m)), prices: prices).Lines.Single();

        (line.VariancePercent, line.DollarImpact).ShouldBe((1.43m, 0.30m));
    }

    [Fact]
    public void A_missing_contract_price_rejects_the_line()
    {
        FakePrices prices = new FakePrices().Add("TRIMBD-1X4-PN", 0m);

        Map(Order("0007", Line("BB-778812", 1, "EA", 1m)), prices: prices).Lines.Single().Reason.ShouldBe("no contract price");
    }

    [Theory]
    [InlineData("0007", "BIGBOX-DC07")]
    [InlineData("0021", "BIGBOX-DC21")]
    [InlineData(null, "BIGBOX-DC07")]
    [InlineData("", "BIGBOX-DC07")]
    public void The_ship_to_is_looked_up_by_partner_location_code_with_the_default_when_none_is_named(string? code, string expected)
    {
        MappedPurchaseOrder mapped = Map(Order(code, Line("BB-778812", 1, "EA", 8.29m)));

        mapped.ShipToId.ShouldBe(expected);
        mapped.ShipToError.ShouldBeNull();
    }

    [Fact]
    public void An_unknown_ship_to_code_has_no_ship_to_rejects_every_line_and_acknowledges_RJ()
    {
        MappedPurchaseOrder mapped = Map(Order("9999", Line("BB-778812", 1, "EA", 8.29m), Line("BB-200110", 1, "EA", 15.64m, "2")));

        (mapped.ShipToId, mapped.ShipToError, mapped.AcknowledgmentType).ShouldBe((null, "Unknown ship-to location code '9999'.", "RJ"));
        mapped.Lines.ShouldAllBe(line => line.Status == LineStatus.Rejected);
        mapped.Lines[0].Reason.ShouldBe("unknown ship-to location '9999'");
    }

    [Fact]
    public void The_requested_delivery_date_comes_from_DTM_002()
    {
        Map(Order("0007", Line("BB-778812", 1, "EA", 8.29m))).RequestedDeliveryDate.ShouldBe(new DateOnly(2026, 12, 17));
    }

    [Fact]
    public void A_requested_date_that_is_not_a_date_is_dropped()
    {
        PurchaseOrder850 order = Order("0007", Line("BB-778812", 1, "EA", 8.29m)) with { RequestedDeliveryDate = "soon" };

        Map(order).RequestedDeliveryDate.ShouldBeNull();
    }

    [Fact]
    public void The_acknowledgment_is_AD_when_every_line_is_accepted_AC_when_some_change_and_RJ_when_none_survive()
    {
        Map(Order("0007", Line("BB-778812", 1, "EA", 8.29m))).AcknowledgmentType.ShouldBe("AD");
        Map(Order("0007", Line("BB-778812", 1, "EA", 8.29m), Line("BB-000000", 1, "EA", 1m, "2"))).AcknowledgmentType.ShouldBe("AC");
        Map(Order("0007", Line("BB-000000", 1, "EA", 1m))).AcknowledgmentType.ShouldBe("RJ");
        Map(Order("0007")).AcknowledgmentType.ShouldBe("RJ");
    }

    [Fact]
    public void RejectAll_rejects_every_line_with_one_reason_and_acknowledges_RJ()
    {
        PurchaseOrder850 order = Order("0007", Line("BB-778812", 24, "EA", 8.29m), Line("BB-200110", 5, "PK", 1m, "2"));

        MappedPurchaseOrder mapped = PurchaseOrderMapper.RejectAll(order, TestPartner.Profile, "duplicate PO", "BIGBOX-DC07");

        mapped.Lines.Select(line => (line.PoLineNumber, line.Status, line.Reason, line.Qty, line.PoUom)).ShouldBe([("1", LineStatus.Rejected, "duplicate PO", 24, "EA"), ("2", LineStatus.Rejected, "duplicate PO", 5, "PK")]);
        (mapped.AcknowledgmentType, mapped.ShipToId, mapped.Hold, mapped.CustomerId).ShouldBe(("RJ", "BIGBOX-DC07", false, "BIGBOX"));
        mapped.OrderLines.ShouldBeEmpty();
    }

    [Fact]
    public void Arguments_are_checked()
    {
        Should.Throw<ArgumentNullException>(() => PurchaseOrderMapper.Map(null!, TestPartner.Profile, TestPartner.Items, TestPartner.Prices, TestPartner.ShipTos, "X"));
        Should.Throw<ArgumentException>(() => PurchaseOrderMapper.Map(Order(null), TestPartner.Profile, TestPartner.Items, TestPartner.Prices, TestPartner.ShipTos, string.Empty));
        Should.Throw<ArgumentException>(() => PurchaseOrderMapper.RejectAll(Order(null), TestPartner.Profile, string.Empty));
    }

    [Theory]
    [InlineData(LineStatus.Accepted, "IA", "accepted")]
    [InlineData(LineStatus.PriceChanged, "IP", "price-changed")]
    [InlineData(LineStatus.QuantityChanged, "IQ", "quantity-changed")]
    [InlineData(LineStatus.Rejected, "IR", "rejected")]
    public void Line_statuses_have_an_ACK_code_and_a_contract_spelling(LineStatus status, string code, string wire)
    {
        (status.ToAckCode(), status.ToWire()).ShouldBe((code, wire));
    }
}
