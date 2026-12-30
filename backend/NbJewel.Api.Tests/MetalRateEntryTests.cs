// Role: Proves staff-entered daily metal rates: shared validation on every provider, the staff-only HTTP route
// (CSRF, permissions, all-store scope) and that a new rate reaches anonymous shop prices on the next read.
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NbJewel.Api.Knowledge;
using NbJewel.Api.Models;
using NbJewel.Api.Repositories;

namespace NbJewel.Api.Tests;

public sealed class MetalRateEntryTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [Theory]
    [MemberData(nameof(Repos.Providers), MemberType = typeof(Repos))]
    public async Task NewRateBecomesTheLatestAndRepricesItems(string provider)
    {
        var repo = Repos.Create(provider);
        var before = (await repo.GetPriceAsync(37, Ct))!; // item 37 is 18K gold
        var added = await repo.AddRateAsync(new("gold", " 18k ", 5900.126m), Ct);
        Assert.Equal(("Gold", "18K", 5900.13m, "INR", Today), (added.MetalType, added.Purity, added.RatePerGram, added.Currency, added.EffectiveDate));
        Assert.Equal(added.Id, (await repo.GetLatestRatesAsync(Ct)).Single(x => x.MetalType == "Gold" && x.Purity == "18K").Id);
        var after = (await repo.GetPriceAsync(37, Ct))!;
        Assert.Equal(5900.13m, after.RatePerGram);
        Assert.Equal(before.RatePerGram, after.Change!.PreviousRatePerGram);
        Assert.True(after.TotalPrice > before.TotalPrice);
    }

    [Theory]
    [MemberData(nameof(Repos.Providers), MemberType = typeof(Repos))]
    public async Task BadRatesAreRefusedAndChangeNothing(string provider)
    {
        var repo = Repos.Create(provider);
        var count = (await repo.GetLatestRatesAsync(Ct)).Count;
        var latestBefore = (await repo.GetLatestRatesAsync(Ct)).Single(x => x.MetalType == "Gold" && x.Purity == "22K").Id;
        foreach (var bad in new MetalRateRequest[]
        {
            new("Gold", "22K", 0), new("Gold", "22K", -5), new("Gold", "22K", 100_000.01m), new("Gold", "22K", 0.004m),
            new("Gold", "22K", 70, Today.AddDays(2)),                     // future
            new("Gold", "22K", 70, new DateOnly(2026, 11, 29)),           // older than the recorded 2026-11-30
            new("Gold", "21K", 70), new("Copper", "22K", 70), new("", "", 70)
        })
            await Assert.ThrowsAsync<DomainValidationException>(() => repo.AddRateAsync(bad, Ct));
        Assert.Equal(count, (await repo.GetLatestRatesAsync(Ct)).Count);
        Assert.Equal(latestBefore, (await repo.GetLatestRatesAsync(Ct)).Single(x => x.MetalType == "Gold" && x.Purity == "22K").Id);
    }

    [Theory]
    [MemberData(nameof(Repos.Providers), MemberType = typeof(Repos))]
    public async Task SameDayRateWinsByHigherId(string provider)
    {
        var repo = Repos.Create(provider);
        await repo.AddRateAsync(new("Gold", "22K", 70), Ct);
        var second = await repo.AddRateAsync(new("Gold", "22K", 71), Ct);
        Assert.Equal(second.Id, (await repo.GetLatestRatesAsync(Ct)).Single(x => x.MetalType == "Gold" && x.Purity == "22K").Id);
    }

    private static async Task Csrf(HttpClient client)
    {
        var token = await client.GetFromJsonAsync<JsonElement>("/api/auth/csrf");
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", token.GetProperty("token").GetString());
    }

    private static async Task<HttpClient> SignedIn(KnowledgeHttpFactory factory, string[] permissions, bool allStores = true)
    {
        await factory.Seed("erp", allStores, permissions);
        var client = factory.CreateClient();
        await Csrf(client);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/login", new { email = "admin@example.test", password = "PasswordExample123!" })).StatusCode);
        await Csrf(client);
        return client;
    }

    private static readonly string[] Allowed = ["items.read", "items.write", "prices.read", "reference.read", "knowledge.manage"];

    [Fact]
    public async Task StaffPostChangesTheAnonymousShopPriceOnTheNextRead()
    {
        await using var factory = new KnowledgeHttpFactory();
        using (var scope = factory.Services.CreateScope())
        {
            var asset = await PreparedStorefrontAsset.Create(factory, 7);
            var database = scope.ServiceProvider.GetRequiredService<KnowledgeDatabase>();
            database.Products.Add(new ProductPublication { ItemId = 7, Published = true, AssetRevisionId = asset.RevisionId });
            await database.SaveChangesAsync();
        }
        using var anonymous = factory.CreateClient();
        var before = (await anonymous.GetFromJsonAsync<JsonElement>("/api/storefront/products/7")).GetProperty("price");
        using var staff = await SignedIn(factory, Allowed);
        using var created = await staff.PostAsJsonAsync("/api/metal-rates", new { metalType = "Gold", purity = "22K", ratePerGram = 7200 }); // item 7 is 22K gold
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var after = (await anonymous.GetFromJsonAsync<JsonElement>("/api/storefront/products/7")).GetProperty("price");
        Assert.Equal(7200m, after.GetProperty("ratePerGram").GetDecimal());
        Assert.Equal(before.GetProperty("ratePerGram").GetDecimal(), after.GetProperty("change").GetProperty("previousRatePerGram").GetDecimal());
        Assert.True(after.GetProperty("totalPrice").GetDecimal() > before.GetProperty("totalPrice").GetDecimal());
        var rates = await anonymous.GetFromJsonAsync<JsonElement>("/api/storefront/metal-rates");
        Assert.Equal(Today.ToString("yyyy-MM-dd"), rates.EnumerateArray().Single(x => x.GetProperty("purity").GetString() == "22K").GetProperty("effectiveDate").GetString());
    }

    [Fact]
    public async Task InvalidRateReturns400WithAMessage()
    {
        await using var factory = new KnowledgeHttpFactory();
        using var staff = await SignedIn(factory, Allowed);
        using var response = await staff.PostAsJsonAsync("/api/metal-rates", new { metalType = "Gold", purity = "18K", ratePerGram = -1 });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("greater than 0", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task RouteNeedsLoginCsrfWritePermissionAndAllStoreScope()
    {
        await using var factory = new KnowledgeHttpFactory();
        var body = new { metalType = "Gold", purity = "18K", ratePerGram = 60 };
        using var anonymous = factory.CreateClient();
        await Csrf(anonymous);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/metal-rates", body)).StatusCode);

        using var staff = await SignedIn(factory, Allowed);
        staff.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await staff.PostAsJsonAsync("/api/metal-rates", body)).StatusCode); // no CSRF token

        await using var readOnly = new KnowledgeHttpFactory();
        using var viewer = await SignedIn(readOnly, ["items.read", "prices.read", "reference.read"]);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsJsonAsync("/api/metal-rates", body)).StatusCode);

        await using var oneStore = new KnowledgeHttpFactory();
        using var branch = await SignedIn(oneStore, Allowed, allStores: false);
        Assert.Equal(HttpStatusCode.Forbidden, (await branch.PostAsJsonAsync("/api/metal-rates", body)).StatusCode);
    }
}
