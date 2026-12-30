// Role: Verifies anonymous storefront reads, publication/category boundaries, and live revocation
// through the real HTTP pipeline with sample items and an in-memory knowledge database only.

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NbJewel.Api.Knowledge;
using NbJewel.Api.Jewelry;
using NbJewel.Api.Repositories;

namespace NbJewel.Api.Tests;

public sealed class PublicCatalogHttpTests
{
    private static async Task Publish(KnowledgeHttpFactory factory, params int[] ids)
    {
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<KnowledgeDatabase>();
        foreach (var id in ids)
        {
            var asset = await PreparedStorefrontAsset.Create(factory, id);
            database.Products.Add(new ProductPublication { ItemId = id, Published = true, AssetRevisionId = asset.RevisionId });
        }
        await database.SaveChangesAsync(); // Includes intentionally excluded/draft legacy records for boundary checks.
    }

    // Necklace 2 is Complete in the Golden Crest Jewellers data; these tests need one published Draft piece.
    private static async Task MakeDraft(KnowledgeHttpFactory factory, int id)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IItemRepository>().UpdateStatusAsync(id, "Draft", default);
    }

    [Fact]
    public async Task AnonymousListReturnsOnlyPublishedCompleteAllowedProducts()
    {
        await using var factory = new KnowledgeHttpFactory();
        // 1 gold necklace, 5 earring, 27 silver necklace are allowed. 2 is a Draft necklace; 11 bangle, 12 nose ring and 13 forehead piece are not website categories.
        await MakeDraft(factory, 2);
        await Publish(factory, 1, 2, 5, 11, 12, 13, 27);
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/storefront/products");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3, body.GetProperty("totalCount").GetInt32());
        Assert.Equal(new[] { 1, 5, 27 }, body.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("id").GetInt32()));
        Assert.Equal(new[] { "necklace", "earrings", "necklace" }, body.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("category").GetString()));
        Assert.True(response.Headers.CacheControl?.NoStore);
        var filtered = await client.GetFromJsonAsync<JsonElement>("/api/storefront/products?metal=silver&search=NKL&pageSize=1");
        Assert.Equal(1, filtered.GetProperty("totalCount").GetInt32());
        Assert.Equal(27, Assert.Single(filtered.GetProperty("items").EnumerateArray()).GetProperty("id").GetInt32());
        var second = await client.GetFromJsonAsync<JsonElement>("/api/storefront/products?page=2&pageSize=2");
        Assert.Equal(27, Assert.Single(second.GetProperty("items").EnumerateArray()).GetProperty("id").GetInt32());
    }

    [Theory]
    [InlineData(11)] // Published bangle remains excluded.
    [InlineData(8)] // Unpublished necklace remains hidden.
    [InlineData(2)] // Published draft remains hidden.
    [InlineData(12)] // Published nose ring remains excluded.
    [InlineData(9999)]
    public async Task AnonymousDetailDoesNotRevealHiddenItems(int id)
    {
        await using var factory = new KnowledgeHttpFactory();
        await MakeDraft(factory, 2);
        await Publish(factory, 11, 7, 2, 12);
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/storefront/products/{id}")).StatusCode);
    }

    [Fact]
    public async Task DetailUsesAnExplicitPublicFieldContractAndRevocationTakesEffectOnNextRequest()
    {
        await using var factory = new KnowledgeHttpFactory();
        await Publish(factory, 7);
        using var client = factory.CreateClient();
        var product = await client.GetFromJsonAsync<JsonElement>("/api/storefront/products/7");
        Assert.Equal(new[] { "category", "code", "grossWeight", "id", "imageUrl", "metalType", "name", "netWeight", "previewAspect", "previewUrl", "price", "purity", "storefront" }, product.EnumerateObject().Select(x => x.Name).Order());
        Assert.Equal(7, product.GetProperty("id").GetInt32());
        Assert.Equal("Gold", product.GetProperty("metalType").GetString());
        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<KnowledgeService>().SetProductAsync(7, false, default);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/storefront/products/7")).StatusCode);
        var after = await client.GetFromJsonAsync<JsonElement>("/api/storefront/products");
        Assert.Equal(0, after.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task PublishedCompleteSamplePlatinumRetainsItsLabelAndMatchingRate()
    {
        await using var factory = new KnowledgeHttpFactory();
        // Golden Crest Jewellers has no platinum piece, so the test turns silver necklace 27 into Platinum 950 first.
        using (var scope = factory.Services.CreateScope())
        {
            var items = scope.ServiceProvider.GetRequiredService<IItemRepository>();
            var item = (await items.GetItemAsync(27, default))!;
            await items.UpdateAsync(27, new(item.Code, item.Name, item.CategoryId, item.DesignId, "Platinum", "950", item.GrossWt, item.NetWt, item.StoneWt, item.MakingType, item.MakingValue, item.Huid, item.ImageUrl), default);
        }
        await Publish(factory, 27);
        using var client = factory.CreateClient();
        var product = await client.GetFromJsonAsync<JsonElement>("/api/storefront/products/27");
        Assert.Equal("Platinum", product.GetProperty("metalType").GetString());
        Assert.Equal("950", product.GetProperty("purity").GetString());
        Assert.True(product.GetProperty("storefront").GetProperty("isSample").GetBoolean());
        Assert.Equal(3200m, product.GetProperty("price").GetProperty("ratePerGram").GetDecimal());
    }

    [Fact]
    public async Task AnonymousRatesKeepActualEffectiveDatesAndReturnOnlyMatchingMetal()
    {
        await using var factory = new KnowledgeHttpFactory();
        using var client = factory.CreateClient();
        var rates = await client.GetFromJsonAsync<JsonElement>("/api/storefront/metal-rates");
        Assert.Equal(5, rates.GetArrayLength());
        Assert.All(rates.EnumerateArray(), rate => Assert.Equal("2026-11-30", rate.GetProperty("effectiveDate").GetString()));
        var platinum = await client.GetFromJsonAsync<JsonElement>("/api/storefront/metal-rates?metal=platinum");
        var row = Assert.Single(platinum.EnumerateArray());
        Assert.Equal("950", row.GetProperty("purity").GetString());
        Assert.Equal("INR", row.GetProperty("currency").GetString());
        Assert.Equal(3200m, row.GetProperty("ratePerGram").GetDecimal());
    }

    [Theory]
    [InlineData("?page=0")]
    [InlineData("?pageSize=101")]
    [InlineData("?page=-1")]
    [InlineData("?pageSize=0")]
    public async Task InvalidPagingIsRejected(string query)
    {
        await using var factory = new KnowledgeHttpFactory();
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/storefront/products" + query)).StatusCode);
    }

    [Fact]
    public async Task PublicationStorageFailureReturnsUnavailableAndNeverFallsBackToAllItems()
    {
        await using var factory = new KnowledgeHttpFactory { DisableKnowledgeProvider = true };
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/api/storefront/products")).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/api/storefront/products/7")).StatusCode);
    }

    [Fact]
    public async Task LocalCustomerStorefrontOriginCanReadPublicRates()
    {
        await using var factory = new KnowledgeHttpFactory(); using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/storefront/metal-rates");
        request.Headers.Add("Origin", "http://localhost:4300");
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Origin", out var origins));
        Assert.Equal("http://localhost:4300", Assert.Single(origins!));
    }

    [Theory]
    [InlineData("Sets")]
    [InlineData("Maang tikka")]
    public async Task PublicCategoriesStayWithinTheRuntimeUploadAndStorefrontContract(string name)
    {
        await using var factory = new KnowledgeHttpFactory(); await Publish(factory, 7);
        using (var scope = factory.Services.CreateScope())
        {
            var categories = await scope.ServiceProvider.GetRequiredService<IItemRepository>().GetCategoriesAsync(default);
            categories.Single(x => x.Id == 3).Name = name;
        }
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/storefront/products/7")).StatusCode);
        Assert.Equal(0, (await client.GetFromJsonAsync<JsonElement>("/api/storefront/products")).GetProperty("totalCount").GetInt32());
    }

    [Theory]
    [InlineData("/api/storefront/products/7/preview")]
    [InlineData("/api/storefront/products/7")]
    [InlineData("/api/storefront/products")]
    public async Task ReplacementBetweenPublicationAndResponseNeverExposesPendingRevision(string route)
    {
        string? pendingRevision = null;
        await using var factory = new KnowledgeHttpFactory { AfterPublicationRead = async sp => {
            var repository = sp.GetRequiredService<IItemImageAssetRepository>();
            var approved = (await repository.GetAsync(7, default))!;
            pendingRevision = Guid.NewGuid().ToString("N");
            var folder = sp.GetRequiredService<ItemCutoutOptions>().RevisionFolder(pendingRevision);
            Directory.CreateDirectory(folder);
            var source = Path.Combine(sp.GetRequiredService<ItemCutoutOptions>().RevisionFolder(approved.RevisionId), "preview.png");
            File.Copy(source, Path.Combine(folder, "preview.png"));
            await repository.SaveAsync(approved with { RevisionId = pendingRevision, QualityReview = "pending" }, default);
        } };
        await Publish(factory, 7);
        using var client = factory.CreateClient(); using var response = await client.GetAsync(route);
        Assert.NotNull(pendingRevision);
        // Fail closed is acceptable. A successful response must never resolve the replacement.
        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task PublicRoutesDoNotProvideWritesOrOpenProtectedErpRoutes()
    {
        await using var factory = new KnowledgeHttpFactory();
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await client.PostAsJsonAsync("/api/storefront/products", new { name = "No write" })).StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await client.PutAsJsonAsync("/api/storefront/products/7", new { name = "No write" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/items")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/metal-rates/latest")).StatusCode);
    }
}
