using DealerQuoteToOrder.Domain.Carts;

namespace DealerQuoteToOrder.Domain.Tests.Carts;

public sealed class CartTests
{
    private static readonly Cart Empty = new(Guid.NewGuid(), "HOMETOWN", "HOMETOWN-YARD", []);

    private static CartLine Line(string productId, string uom, int qty, LineConfiguration? configuration = null) =>
        new(Guid.NewGuid(), productId, uom, qty, configuration);

    private static LineConfiguration Configuration() => new(
        "entry-door",
        new Dictionary<string, string> { ["material"] = "steel" },
        new Dictionary<string, string> { ["unitWidthIn"] = "38" },
        0m,
        10);

    [Fact]
    public void A_new_cart_is_empty()
    {
        Empty.IsEmpty.ShouldBeTrue();
    }

    [Fact]
    public void Adding_a_line_makes_the_cart_non_empty_and_leaves_the_original_unchanged()
    {
        Cart cart = Empty.Add(Line("LAP-8-PINE", "EA", 2));

        cart.IsEmpty.ShouldBeFalse();
        cart.Lines.Count.ShouldBe(1);
        Empty.IsEmpty.ShouldBeTrue();
    }

    [Fact]
    public void Adding_the_same_product_and_unit_merges_quantities()
    {
        Cart cart = Empty.Add(Line("LAP-8-PINE", "EA", 2)).Add(Line("LAP-8-PINE", "EA", 3));

        cart.Lines.Count.ShouldBe(1);
        cart.Lines[0].Qty.ShouldBe(5);
    }

    [Fact]
    public void Adding_the_same_product_in_another_unit_appends()
    {
        Cart cart = Empty.Add(Line("LAP-8-PINE", "EA", 2)).Add(Line("LAP-8-PINE", "CT", 1));

        cart.Lines.Count.ShouldBe(2);
    }

    [Fact]
    public void Configured_lines_are_always_appended()
    {
        Cart cart = Empty
            .Add(Line("ENTRY-DOOR-SYS", "EA", 1, Configuration()))
            .Add(Line("ENTRY-DOOR-SYS", "EA", 1, Configuration()));

        cart.Lines.Count.ShouldBe(2);
        cart.Lines.ShouldAllBe(line => line.Configuration != null);
    }

    [Fact]
    public void A_plain_line_does_not_merge_into_a_configured_line()
    {
        Cart cart = Empty.Add(Line("ENTRY-DOOR-SYS", "EA", 1, Configuration())).Add(Line("ENTRY-DOOR-SYS", "EA", 1));

        cart.Lines.Count.ShouldBe(2);
    }

    [Fact]
    public void Changing_the_quantity_updates_only_that_line()
    {
        CartLine first = Line("LAP-8-PINE", "EA", 2);
        CartLine second = Line("STARTER-STRIP", "EA", 4);
        Cart cart = Empty.Add(first).Add(second).ChangeQty(first.Id, 9);

        cart.Lines.Single(line => line.Id == first.Id).Qty.ShouldBe(9);
        cart.Lines.Single(line => line.Id == second.Id).Qty.ShouldBe(4);
    }

    [Fact]
    public void Changing_the_quantity_of_an_unknown_line_throws()
    {
        Should.Throw<KeyNotFoundException>(() => Empty.ChangeQty(Guid.NewGuid(), 2));
    }

    [Fact]
    public void Changing_the_quantity_below_one_throws()
    {
        CartLine line = Line("LAP-8-PINE", "EA", 2);

        Should.Throw<ArgumentOutOfRangeException>(() => Empty.Add(line).ChangeQty(line.Id, 0));
    }

    [Fact]
    public void Removing_a_line_drops_it()
    {
        CartLine first = Line("LAP-8-PINE", "EA", 2);
        CartLine second = Line("STARTER-STRIP", "EA", 4);

        Cart cart = Empty.Add(first).Add(second).Remove(first.Id);

        cart.Lines.Select(line => line.Id).ToList().ShouldBe([second.Id]);
    }

    [Fact]
    public void Removing_the_last_line_empties_the_cart()
    {
        CartLine line = Line("LAP-8-PINE", "EA", 2);

        Empty.Add(line).Remove(line.Id).IsEmpty.ShouldBeTrue();
    }

    [Fact]
    public void Removing_an_unknown_line_leaves_the_cart_unchanged()
    {
        Cart cart = Empty.Add(Line("LAP-8-PINE", "EA", 2));

        cart.Remove(Guid.NewGuid()).Lines.Count.ShouldBe(1);
    }
}
