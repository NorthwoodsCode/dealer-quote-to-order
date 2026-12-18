using DealerQuoteToOrder.Edi.Reconciliation;

namespace DealerQuoteToOrder.Edi.Tests.Reconciliation;

public sealed class LineReconcilerTests
{
    private static AcknowledgedLine Ack(string number, string? product, decimal? price, int qty = 1, string? uom = "EA") =>
        new(number, product, uom, qty, price);

    private static ConfirmedLine Confirmed(string product, decimal price, int qty = 1, string uom = "EA") =>
        new(product, uom, qty, price);

    private static readonly AcknowledgedLine[] PriceVarianceAcknowledged =
    [
        Ack("1", "LAP-8-PINE", 14.70m, 60),
        Ack("2", "CORNER-POST-OS", 19.80m, 30),
        Ack("3", "DR-ST-36-80-6P", 408.00m, 4),
    ];

    private static readonly ConfirmedLine[] PriceVarianceConfirmed =
    [
        Confirmed("LAP-8-PINE", 14.70m, 60),
        Confirmed("CORNER-POST-OS", 19.47m, 30),
        Confirmed("DR-ST-36-80-6P", 408.00m, 4),
    ];

    [Fact]
    public void The_price_variance_order_differs_only_on_the_line_accepted_inside_the_tolerance()
    {
        IReadOnlyList<ReconciledLine> lines = LineReconciler.Reconcile(PriceVarianceAcknowledged, PriceVarianceConfirmed, invoiced: true);

        lines.Select(line => line.Comparison).ShouldBe([LineComparison.Matched, LineComparison.Differs, LineComparison.Matched]);
        lines.Select(line => line.Delta).ShouldBe([0m, 9.90m, 0m]);
        (lines[1].Line.UnitPrice, lines[1].OrderUnitPrice, lines[1].InvoicedUnitPrice).ShouldBe((19.80m, 19.47m, 19.47m));
        ReconciliationTotals.Of(lines).ShouldBe(new ReconciliationTotals(3, 1, 0, 0, 0, 9.90m, 9.90m));
    }

    [Fact]
    public void An_order_without_an_invoice_is_pending_on_every_line_and_its_total_counts_nothing()
    {
        IReadOnlyList<ReconciledLine> lines = LineReconciler.Reconcile(PriceVarianceAcknowledged, PriceVarianceConfirmed, invoiced: false);

        lines.ShouldAllBe(line => line.Comparison == LineComparison.Pending);
        lines.ShouldAllBe(line => line.Delta == null && line.InvoicedUnitPrice == null);
        lines.Select(line => line.OrderUnitPrice).ShouldBe([14.70m, 19.47m, 408.00m]);
        ReconciliationTotals.Of(lines).ShouldBe(new ReconciliationTotals(0, 0, 3, 0, 0, 0m, 0m));
    }

    [Fact]
    public void A_rejected_line_has_no_prices_and_is_not_counted()
    {
        IReadOnlyList<ReconciledLine> lines = LineReconciler.Reconcile(
            [Ack("1", null, null, uom: null), Ack("2", "LAP-8-PINE", 14.70m)],
            [Confirmed("LAP-8-PINE", 14.70m)],
            invoiced: true);

        lines[0].ShouldBe(new ReconciledLine(lines[0].Line, null, null, LineComparison.Rejected, null));
        lines[1].Comparison.ShouldBe(LineComparison.Matched);
        ReconciliationTotals.Of(lines).ShouldBe(new ReconciliationTotals(1, 0, 0, 0, 0, 0m, 0m));
    }

    [Fact]
    public void Two_PO_lines_of_one_product_and_unit_are_ambiguous_because_the_cart_merged_them()
    {
        IReadOnlyList<ReconciledLine> lines = LineReconciler.Reconcile(
            [Ack("1", "LAP-8-PINE", 14.70m, 10), Ack("2", "LAP-8-PINE", 14.70m, 5)],
            [Confirmed("LAP-8-PINE", 14.70m, 15)],
            invoiced: true);

        lines.ShouldAllBe(line => line.Comparison == LineComparison.Ambiguous);
        lines.ShouldAllBe(line => line.OrderUnitPrice == null && line.InvoicedUnitPrice == null && line.Delta == null);
        ReconciliationTotals.Of(lines).ShouldBe(new ReconciliationTotals(0, 0, 0, 2, 0, 0m, 0m));
    }

    [Fact]
    public void A_line_the_order_does_not_carry_is_unmatched()
    {
        IReadOnlyList<ReconciledLine> lines = LineReconciler.Reconcile([Ack("1", "LAP-8-PINE", 14.70m)], [], invoiced: true);

        lines.Single().ShouldBe(new ReconciledLine(lines[0].Line, null, null, LineComparison.Unmatched, null));
        ReconciliationTotals.Of(lines).ShouldBe(new ReconciliationTotals(0, 0, 0, 0, 1, 0m, 0m));
    }

    [Fact]
    public void A_confirmed_line_with_another_quantity_is_ambiguous()
    {
        IReadOnlyList<ReconciledLine> lines = LineReconciler.Reconcile([Ack("1", "LAP-8-PINE", 14.70m, 10)], [Confirmed("LAP-8-PINE", 14.70m, 12)], invoiced: true);

        lines.Single().Comparison.ShouldBe(LineComparison.Ambiguous);
    }

    [Fact]
    public void Lines_match_by_product_and_unit_so_another_unit_of_the_same_product_is_its_own_line()
    {
        IReadOnlyList<ReconciledLine> lines = LineReconciler.Reconcile(
            [Ack("1", "LAP-8-PINE", 14.70m, 10), Ack("2", "LAP-8-PINE", 176.40m, 1, "CT")],
            [Confirmed("LAP-8-PINE", 176.40m, 1, "CT"), Confirmed("LAP-8-PINE", 14.70m, 10)],
            invoiced: true);

        lines.Select(line => line.Comparison).ShouldBe([LineComparison.Matched, LineComparison.Matched]);
        lines.Select(line => line.OrderUnitPrice).ShouldBe([14.70m, 176.40m]);
    }

    [Fact]
    public void Offsetting_lines_net_to_zero_but_the_absolute_sum_still_shows_them()
    {
        IReadOnlyList<ReconciledLine> lines = LineReconciler.Reconcile(
            [Ack("1", "A", 10.50m, 2), Ack("2", "B", 9.00m, 2)],
            [Confirmed("A", 10.00m, 2), Confirmed("B", 9.50m, 2)],
            invoiced: true);

        lines.Select(line => line.Delta).ShouldBe([1.00m, -1.00m]);
        lines.ShouldAllBe(line => line.Comparison == LineComparison.Differs);
        ReconciliationTotals.Of(lines).ShouldBe(new ReconciliationTotals(2, 2, 0, 0, 0, 0m, 2.00m));
    }

    [Fact]
    public void A_difference_under_half_a_cent_on_the_line_is_matched()
    {
        IReadOnlyList<ReconciledLine> lines = LineReconciler.Reconcile([Ack("1", "A", 14.7001m, 3)], [Confirmed("A", 14.70m, 3)], invoiced: true);

        (lines.Single().Comparison, lines.Single().Delta).ShouldBe((LineComparison.Matched, 0m));
    }

    [Theory]
    [InlineData(10.005, 0.00)]
    [InlineData(10.015, 0.02)]
    [InlineData(10.025, 0.02)]
    public void The_delta_rounds_half_to_even_like_the_rest_of_the_pipeline(double acknowledged, double expected)
    {
        IReadOnlyList<ReconciledLine> lines = LineReconciler.Reconcile([Ack("1", "A", (decimal)acknowledged)], [Confirmed("A", 10.00m)], invoiced: true);

        lines.Single().Delta.ShouldBe((decimal)expected);
    }

    [Fact]
    public void Nothing_in_gives_nothing_out()
    {
        LineReconciler.Reconcile([], [], invoiced: true).ShouldBeEmpty();
        ReconciliationTotals.Of([]).ShouldBe(new ReconciliationTotals(0, 0, 0, 0, 0, 0m, 0m));
    }

    [Theory]
    [InlineData(LineComparison.Matched, "matched")]
    [InlineData(LineComparison.Differs, "differs")]
    [InlineData(LineComparison.Pending, "pending")]
    [InlineData(LineComparison.Rejected, "rejected")]
    [InlineData(LineComparison.Ambiguous, "ambiguous")]
    [InlineData(LineComparison.Unmatched, "unmatched")]
    public void Comparison_names_are_the_contract_values(LineComparison comparison, string wire)
    {
        comparison.ToWire().ShouldBe(wire);
    }
}
