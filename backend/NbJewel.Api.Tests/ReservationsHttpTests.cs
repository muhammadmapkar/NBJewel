// Role: Proves ERP staff can read customers' reservation requests for their own business and stores only,
// that customers and anonymous callers cannot, and that one unreadable customer row is counted instead of hiding the list.
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NbJewel.Api.Controllers;
using NbJewel.Api.Identity;
using NbJewel.Api.Knowledge;
using NbJewel.Api.Storefront;

namespace NbJewel.Api.Tests;

public sealed class ReservationsHttpTests
{
    private static readonly string[] StaffPermissions = ["items.read", "stock.read"];

    private static async Task<HttpClient> Staff(KnowledgeHttpFactory factory, string[]? permissions = null, bool allStores = true)
    {
        await factory.Seed("erp", allStores, permissions ?? StaffPermissions);
        var client = factory.CreateClient();
        await CustomerPortalHttpTests.Login(client);
        return client;
    }

    [Fact]
    public async Task CustomerRequestAppearsForStaffWithCustomerStoreDateAndItemNames()
    {
        await using var factory = new KnowledgeHttpFactory();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<KnowledgeDatabase>();
            var asset = await PreparedStorefrontAsset.Create(factory, 7);
            db.Products.Add(new ProductPublication { ItemId = 7, Published = true, AssetRevisionId = asset.RevisionId });
            await db.SaveChangesAsync();
        }
        using var customer = factory.CreateClient();
        await CustomerPortalHttpTests.Token(customer);
        Assert.Equal(HttpStatusCode.OK, (await customer.PostAsJsonAsync("/api/auth/register", new { email = "buyer@example.test", password = "PasswordExample123!" })).StatusCode);
        await CustomerPortalHttpTests.Token(customer);
        Assert.Equal(HttpStatusCode.OK, (await customer.PostAsJsonAsync("/api/customer/bag", new { id = "7", source = "erp" })).StatusCode);
        var visit = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        Assert.Equal(HttpStatusCode.OK, (await customer.PostAsJsonAsync("/api/customer/reservations",
            new { requestId = Guid.NewGuid().ToString(), storeId = "1", source = "erp", name = "Asha Buyer", phone = "+971 50 123 4567", date = visit, items = new[] { "7" } })).StatusCode);

        using var staff = await Staff(factory);
        var list = await staff.GetFromJsonAsync<JsonElement>("/api/reservations");
        var row = Assert.Single(list.GetProperty("reservations").EnumerateArray());
        Assert.StartsWith("NBJ-", row.GetProperty("reference").GetString());
        Assert.Equal("Asha Buyer", row.GetProperty("customer").GetString());
        Assert.Equal("+971 50 123 4567", row.GetProperty("phone").GetString());
        Assert.Equal("1", row.GetProperty("storeId").GetString());
        Assert.Equal(visit.ToString("yyyy-MM-dd"), row.GetProperty("visitDate").GetString());
        Assert.Equal("requested", row.GetProperty("status").GetString());
        var item = Assert.Single(row.GetProperty("items").EnumerateArray());
        Assert.Equal(("MAA-NKL-107", "Seven Strand Satlari"), (item.GetProperty("code").GetString(), item.GetProperty("name").GetString()));
        Assert.Equal(0, list.GetProperty("skipped").GetInt32());
    }

    [Fact]
    public async Task OnlyStaffWithItemAndStockReadCanCallIt()
    {
        await using var factory = new KnowledgeHttpFactory();
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/reservations")).StatusCode);

        await using var customerFactory = new KnowledgeHttpFactory();
        await customerFactory.Seed("customer", false, []);
        using var customer = customerFactory.CreateClient();
        await CustomerPortalHttpTests.Login(customer);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/reservations")).StatusCode);

        await using var noStock = new KnowledgeHttpFactory();
        using var limited = await Staff(noStock, ["items.read"]);
        Assert.Equal(HttpStatusCode.Forbidden, (await limited.GetAsync("/api/reservations")).StatusCode);
    }

    [Fact]
    public async Task MissingBoundaryVerdictFailsClosed()
    {
        var controller = new ReservationsController(null!, null!, null!) { ControllerContext = new() { HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext() } };
        Assert.IsType<Microsoft.AspNetCore.Mvc.ForbidResult>((await controller.List(default)).Result);
    }

    private static async Task Save(KnowledgeHttpFactory factory, string userId, string slug, params CustomerReservation[] reservations)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<CustomerPortal>().SaveAsync(userId, null, new("Saved", "1234567", [], reservations.ToList()), default, slug);
    }
    private static CustomerReservation Reservation(string reference, string storeId, int minutesAgo) =>
        new(reference, Guid.NewGuid().ToString(), "Customer " + reference, "1234567", "Store " + storeId, storeId, "erp", "2026-12-01", ["7"], DateTimeOffset.UtcNow.AddMinutes(-minutesAgo));

    [Fact]
    public async Task StaffSeeOnlyTheirStoresOwnBusinessNewestFirstAndBadRowsAreCounted()
    {
        await using var factory = new KnowledgeHttpFactory();
        await Save(factory, "customer-a", "nb-jewel-gold", Reservation("OLD-STORE1", "1", 30), Reservation("NEW-STORE2", "2", 5));
        await Save(factory, "customer-b", "other-shop", Reservation("OTHER-BUSINESS", "1", 1));
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IdentityDatabase>();
            db.CustomerPortals.Add(new CustomerPortalRecord { Id = "customer-bad", Json = "{ not json" });
            await db.SaveChangesAsync();
        }

        using var everywhere = await Staff(factory);
        var all = await everywhere.GetFromJsonAsync<JsonElement>("/api/reservations");
        Assert.Equal(["NEW-STORE2", "OLD-STORE1"], all.GetProperty("reservations").EnumerateArray().Select(x => x.GetProperty("reference").GetString()!).ToArray());
        Assert.Equal(1, all.GetProperty("skipped").GetInt32());

        // The seeded branch account holds a grant for store 1 only, so store 2 requests stay hidden from it.
        await using var branchFactory = new KnowledgeHttpFactory();
        await Save(branchFactory, "customer-a", "nb-jewel-gold", Reservation("OLD-STORE1", "1", 30), Reservation("NEW-STORE2", "2", 5));
        using var branch = await Staff(branchFactory, allStores: false);
        var mine = await branch.GetFromJsonAsync<JsonElement>("/api/reservations");
        Assert.Equal(["OLD-STORE1"], mine.GetProperty("reservations").EnumerateArray().Select(x => x.GetProperty("reference").GetString()!).ToArray());
    }
}
