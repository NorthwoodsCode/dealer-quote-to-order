using DealerQuoteToOrder.Domain.Orders;

namespace DealerQuoteToOrder.Domain.Tests.Orders;

public sealed class OrderTests
{
    [Theory]
    [InlineData(1, "W-000001")]
    [InlineData(42, "W-000042")]
    [InlineData(123456, "W-123456")]
    public void Formats_a_sequence_as_w_and_six_digits(int sequence, string expected)
    {
        WebOrderNumbers.Format(sequence).ShouldBe(expected);
    }

    [Theory]
    [InlineData("W-000001", true)]
    [InlineData("W-999999", true)]
    [InlineData("W-00001", false)]
    [InlineData("W-0000001", false)]
    [InlineData("X-000001", false)]
    [InlineData("w-000001", false)]
    [InlineData("W-00000A", false)]
    [InlineData("", false)]
    public void Validates_web_order_numbers(string value, bool expected)
    {
        WebOrderNumbers.IsValid(value).ShouldBe(expected);
    }

    [Fact]
    public void Null_is_not_a_valid_web_order_number()
    {
        WebOrderNumbers.IsValid(null!).ShouldBeFalse();
    }

    [Fact]
    public void Formatting_rejects_sequences_outside_six_digits()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => WebOrderNumbers.Format(0));
        Should.Throw<ArgumentOutOfRangeException>(() => WebOrderNumbers.Format(1_000_000));
    }

    [Fact]
    public void Order_total_is_the_sum_of_the_extended_prices()
    {
        Order order = new(
            "W-000001",
            "HOMETOWN",
            "HOMETOWN-YARD",
            "PO-77",
            null,
            null,
            OrderSource.Web,
            OrderStatus.Queued,
            [
                new OrderLine(1, "LAP-8-PINE", "Lap Siding", "EA", 2, 16.93m, 33.86m, null),
                new OrderLine(2, "STARTER-STRIP", "Starter Strip", "EA", 1, 5.84m, 5.84m, null),
            ],
            "USD",
            "key-1",
            DateTimeOffset.UnixEpoch);

        order.Total.ShouldBe(39.70m);
    }
}
