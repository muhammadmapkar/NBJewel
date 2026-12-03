// Role: Names the rate-limit policy used by the owner jewelry endpoints. The old shared owner PIN is gone:
// ERP sign in, permission and CSRF checks (ErpBoundaryFilter) now protect those endpoints.

namespace NbJewel.Api.Jewelry;

public static class OwnerPin
{
    // Rate limit policy name for the owner endpoints (set up in Program.cs).
    public const string RateLimitPolicy = "owner";
}
