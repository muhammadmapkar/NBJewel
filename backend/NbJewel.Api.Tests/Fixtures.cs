// Role: Names the test-only fixture files that replace sample files for tests needing data the Golden Crest Jewellers demo does not have.
namespace NbJewel.Api.Tests;

internal static class Fixtures
{
    // Sizes for bangles 11 (variants 11, 12, 13) and 24 (variant 21). The demo bangles have no sizes.
    public static readonly (string Fixture, string Target) BangleSizes = ("variants.bangle-sizes.json", "variants.json");
}
