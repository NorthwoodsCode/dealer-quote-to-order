using DealerQuoteToOrder.Edi.Partners;
using DealerQuoteToOrder.Edi.Tests.Support;

namespace DealerQuoteToOrder.Edi.Tests.Partners;

public sealed class ItemCrossReferenceTests
{
    [Fact]
    public void The_committed_BIGBOX_file_has_13_items_keyed_on_the_buyer_part_number()
    {
        ItemCrossReference items = TestPartner.Items;

        items.Entries.Count.ShouldBe(13);
        items.Find("BB-778812").ShouldBe(new ItemCrossReferenceEntry("BB-778812", "TRIMBD-1X4-PN", "TRIM BOARD 1X4 PINE"));
        items.Find("BB-000000").ShouldBeNull();
    }

    [Fact]
    public void Fields_are_trimmed_blank_lines_are_ignored_and_the_description_keeps_its_commas()
    {
        ItemCrossReference items = ItemCrossReference.Parse("\n BuyerPartNumber , ProductId , Description \r\n\r\n A1 , P1 , Big, bold item \r\n\r\nA2,P2\r\n");

        items.Entries.ShouldBe([new ItemCrossReferenceEntry("A1", "P1", "Big, bold item"), new ItemCrossReferenceEntry("A2", "P2", string.Empty)]);
    }

    [Theory]
    [InlineData("", "header")]
    [InlineData("a,b,c\nA1,P1,x", "header")]
    [InlineData("buyerPartNumber,productId,description\nA1", "needs a buyer part number")]
    [InlineData("buyerPartNumber,productId,description\n,P1,x", "needs a buyer part number")]
    [InlineData("buyerPartNumber,productId,description\nA1,,x", "needs a buyer part number")]
    [InlineData("buyerPartNumber,productId,description\nA1,P1,x\nA1,P2,y", "appears more than once")]
    public void A_malformed_file_names_the_problem(string csv, string message)
    {
        Should.Throw<PartnerConfigurationException>(() => ItemCrossReference.Parse(csv)).Message.ShouldContain(message);
    }

    [Fact]
    public void A_header_only_file_is_an_empty_cross_reference()
    {
        ItemCrossReference.Parse("buyerPartNumber,productId,description\n").Entries.ShouldBeEmpty();
    }
}
