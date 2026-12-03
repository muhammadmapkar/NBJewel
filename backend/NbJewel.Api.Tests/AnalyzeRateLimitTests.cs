// Role: Proves the ERP photo-analysis limit has its own bucket, so heavy staff use never blocks sign-in on a shared address.
using System.Net;
using System.Net.Http.Json;

namespace NbJewel.Api.Tests;

public sealed class AnalyzeRateLimitTests
{
    [Fact]
    public async Task TwentyFirstAnalyzeCallIsRefusedButSignInStillWorks()
    {
        await using var factory = new KnowledgeHttpFactory();
        await factory.Seed("erp", true, ["items.read", "items.write", "prices.read", "status.read"]);
        using var staff = factory.CreateClient();
        await CustomerPortalHttpTests.Login(staff);
        var body = new { revisionId = new string('a', 32) };
        for (var i = 0; i < 20; i++)
            Assert.Equal(HttpStatusCode.Conflict, (await staff.PostAsJsonAsync("/api/items/7/image/analyze", body)).StatusCode); // no preview yet, but the call counts
        Assert.Equal(HttpStatusCode.TooManyRequests, (await staff.PostAsJsonAsync("/api/items/7/image/analyze", body)).StatusCode);

        using var other = factory.CreateClient(); // same test address, fresh session: sign-in has its own, untouched allowance
        await CustomerPortalHttpTests.Token(other);
        Assert.Equal(HttpStatusCode.OK, (await other.PostAsJsonAsync("/api/auth/login", new { email = "admin@example.test", password = "PasswordExample123!" })).StatusCode);
    }
}
