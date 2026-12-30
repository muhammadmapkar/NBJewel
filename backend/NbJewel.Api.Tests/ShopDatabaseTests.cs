// Role: Checks that SQL mode gives every shop its own database and keeps the demo shop's configured one.
using NbJewel.Api.Businesses;
namespace NbJewel.Api.Tests;

public sealed class ShopDatabaseTests
{
    private const string Demo = "Server=127.0.0.1,1434;Database=NBJewelDemo;User ID=sa;Password=Synthetic!Only123;TrustServerCertificate=True";

    [Fact]
    public void DemoShopKeepsItsDatabaseAndOtherShopsGetTheirOwn()
    {
        Assert.Contains("Initial Catalog=NBJewelDemo;", BusinessStorage.ShopConnection(Demo, BusinessRegistry.DemoSlug));
        var dubai = BusinessStorage.ShopConnection(Demo, "nb-jewel-dubai");
        Assert.Contains("Initial Catalog=NBJewelDemo_nb_jewel_dubai;", dubai);
        Assert.Contains("Data Source=127.0.0.1,1434", dubai);
        Assert.NotEqual(dubai, BusinessStorage.ShopConnection(Demo, "nb-jewel-chennai"));
    }

    [Fact]
    public void ConnectionWithoutDatabaseNameIsRefused() =>
        Assert.Throws<InvalidOperationException>(() => BusinessStorage.ShopConnection("Server=127.0.0.1;User ID=sa", "nb-jewel-dubai"));
}
