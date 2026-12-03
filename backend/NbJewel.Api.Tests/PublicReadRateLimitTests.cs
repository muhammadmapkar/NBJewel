// Role: Proves public shop JSON reads are limited per client address (configurable), while preview images and
// other routes are not, and that the limit is generous by default so normal browsing is never blocked.
using System.Net;

namespace NbJewel.Api.Tests;

public sealed class PublicReadRateLimitTests
{
    [Fact]
    public async Task ShopJsonReadsShareOneConfiguredLimitButPreviewsAndAuthAreNotCounted()
    {
        await using var factory = new KnowledgeHttpFactory { TestConfiguration = new() { ["PUBLIC_READ_LIMIT_PER_MINUTE"] = "5" } };
        using var client = factory.CreateClient();
        for (var i = 0; i < 5; i++) Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/storefront/metal-rates")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync("/api/storefront/metal-rates")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync("/api/storefront/products")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync("/api/shops/nb-jewel-demo/products")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/storefront/products/7/preview")).StatusCode); // unpublished, but not limited
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/csrf")).StatusCode);
    }

    [Fact]
    public async Task DefaultAllowanceCoversAHundredPageLoads()
    {
        await using var factory = new KnowledgeHttpFactory();
        using var client = factory.CreateClient();
        for (var i = 0; i < 100; i++) Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/storefront/products")).StatusCode);
    }
}
