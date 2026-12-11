using DealerQuoteToOrder.Domain.Customers;
using DealerQuoteToOrder.Domain.Seed;
using DealerQuoteToOrder.Domain.Settings;
using DealerQuoteToOrder.Domain.Users;

namespace DealerQuoteToOrder.Domain.Tests.Seed;

public sealed class SeedDataTests
{
    private readonly SeedSnapshot seed = SeedData.Load();

    [Fact]
    public void Seeds_the_three_dealers_from_the_spec()
    {
        seed.Customers.Select(customer => customer.Id).ShouldBe(["HOMETOWN", "LAKESIDE", "BIGBOX"], ignoreOrder: true);
        seed.Customers.Single(customer => customer.Id == "HOMETOWN").Name.ShouldBe("Hometown Lumber");
        seed.Customers.Single(customer => customer.Id == "LAKESIDE").Name.ShouldBe("Lakeside Builders Supply");
        seed.Customers.Single(customer => customer.Id == "BIGBOX").Name.ShouldBe("BigBox Home Centers");
    }

    [Fact]
    public void Hometown_has_two_ship_tos_and_is_a_web_customer()
    {
        Customer hometown = seed.Customers.Single(customer => customer.Id == "HOMETOWN");

        hometown.ShipTos.Count.ShouldBe(2);
        hometown.IsEdiPartner.ShouldBeFalse();
    }

    [Fact]
    public void Bigbox_is_the_edi_partner_with_three_distribution_centers()
    {
        Customer bigbox = seed.Customers.Single(customer => customer.Id == "BIGBOX");

        bigbox.IsEdiPartner.ShouldBeTrue();
        bigbox.ShipTos.Count.ShouldBe(3);
        bigbox.ShipTos.ShouldAllBe(shipTo => shipTo.PartnerLocationCode != null);
        bigbox.ShipTos.ShouldContain(shipTo => shipTo.PartnerLocationCode == "0007" && shipTo.Name == "BigBox DC 07");
    }

    [Fact]
    public void Every_customer_has_exactly_one_default_ship_to()
    {
        foreach (Customer customer in seed.Customers)
        {
            customer.ShipTos.Count(shipTo => shipTo.IsDefault).ShouldBe(1, customer.Id);
            customer.DefaultShipTo.IsDefault.ShouldBeTrue();
        }
    }

    [Fact]
    public void Ship_to_ids_are_unique_across_customers()
    {
        List<string> ids = seed.Customers.SelectMany(customer => customer.ShipTos).Select(shipTo => shipTo.Id).ToList();

        ids.ShouldBeUnique();
    }

    [Fact]
    public void Seeds_the_three_users_from_the_spec()
    {
        seed.Users.Select(user => user.Email).ShouldBe(["buyer@hometown.demo", "buyer@lakeside.demo", "ops@northwoods.demo"], ignoreOrder: true);

        DemoUser hometownBuyer = seed.Users.Single(user => user.Email == "buyer@hometown.demo");
        hometownBuyer.Role.ShouldBe(UserRole.Buyer);
        hometownBuyer.CustomerId.ShouldBe("HOMETOWN");

        DemoUser lakesideBuyer = seed.Users.Single(user => user.Email == "buyer@lakeside.demo");
        lakesideBuyer.Role.ShouldBe(UserRole.Buyer);
        lakesideBuyer.CustomerId.ShouldBe("LAKESIDE");

        DemoUser ops = seed.Users.Single(user => user.Email == "ops@northwoods.demo");
        ops.Role.ShouldBe(UserRole.Ops);
        ops.CustomerId.ShouldBeNull();
    }

    [Fact]
    public void Every_buyer_references_a_seeded_customer()
    {
        HashSet<string> customerIds = seed.Customers.Select(customer => customer.Id).ToHashSet();

        seed.Users.Where(user => user.Role == UserRole.Buyer)
            .ShouldAllBe(user => user.CustomerId != null && customerIds.Contains(user.CustomerId));
    }

    [Fact]
    public void Seeds_the_three_warehouses_from_the_spec()
    {
        seed.Warehouses.Select(warehouse => warehouse.Id).ShouldBe(["WI1", "MN1", "PA1"], ignoreOrder: true);
    }

    [Fact]
    public void Settings_require_sign_in_to_see_prices_and_keep_webmcp_off_by_default()
    {
        seed.Settings.StorefrontAccess.ShouldBe(StorefrontAccess.SignInRequiredToAddToCartOrSeePrices);
        seed.Settings.RealTimePricing.ShouldBeTrue();
        seed.Settings.RealTimeInventory.ShouldBeTrue();
        seed.Settings.EnableWebMcpTools.ShouldBeFalse();
        seed.Settings.AgentToolsEnabled.ShouldBeTrue();
        seed.Settings.Brand.ShouldBe("Northwoods Demo Supply");
        seed.Settings.DemoBadge.ShouldBe("Demo: fictional company and data");
    }

    [Fact]
    public void Loading_twice_yields_equal_data()
    {
        SeedSnapshot again = SeedData.Load();

        again.Customers.Select(customer => customer.Id).ShouldBe(seed.Customers.Select(customer => customer.Id));
        again.Users.Select(user => user.Email).ShouldBe(seed.Users.Select(user => user.Email));
        again.Warehouses.Select(warehouse => warehouse.Id).ShouldBe(seed.Warehouses.Select(warehouse => warehouse.Id));
        again.Settings.ShouldBe(seed.Settings);
    }
}
