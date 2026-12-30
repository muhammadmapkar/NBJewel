// Role: Test helper that builds a fresh SampleItemRepository from the real
// sample-data folder, so each test starts from the same data and changes
// made in one test never leak into another. CreateWith swaps sample files for
// test-only fixture files: for example the poisoned rates file, whose 22K gold rate
// is the deliberately wrong value of 1.00, or bangle sizes, which the Golden Crest Jewellers demo
// data does not have.
// DataFolder gives the same data to the SQL tests, so both providers load identical files.

using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using NbJewel.Api.Repositories;

namespace NbJewel.Api.Tests;

internal static class SampleRepositoryFactory
{
    public static SampleItemRepository Create() => new(new TestEnvironment(FindRoot()));

    public static SampleItemRepository CreateWithPoisonedRates() => CreateWithRates("metal-rates.poisoned.json");

    public static SampleItemRepository CreateWithRates(string fixtureFile) => CreateWith((fixtureFile, "metal-rates.json"));

    public static SampleItemRepository CreateWith(params (string Fixture, string Target)[] files) => new(new TestEnvironment(ContentRootWith(files)));

    // The repository root: the folder that holds sample-data and docs.
    public static string FindRoot()
    {
        var path = Directory.GetCurrentDirectory();
        // The output directory also contains copied sample data, but not the source SQL schemas.
        while (path is not null && !(File.Exists(Path.Combine(path, "sample-data", "items.json")) &&
            File.Exists(Path.Combine(path, "docs", "item_catalog_schema.sql")))) path = Directory.GetParent(path)?.FullName;
        return path ?? throw new DirectoryNotFoundException("The source sample-data and SQL schema directory was not found.");
    }

    // A sample-data folder path. With fixture files, it is a temp copy with those files swapped in.
    public static string DataFolder(params (string Fixture, string Target)[] files) => Path.Combine(files.Length == 0 ? FindRoot() : ContentRootWith(files), "sample-data");

    private static string ContentRootWith((string Fixture, string Target)[] files)
    {
        var folder = Path.Combine(Path.GetTempPath(), "nbjewel-fixture-" + Guid.NewGuid().ToString("N"));
        var data = Path.Combine(folder, "sample-data");
        Directory.CreateDirectory(data);
        foreach (var file in Directory.GetFiles(Path.Combine(FindRoot(), "sample-data"), "*.json"))
            File.Copy(file, Path.Combine(data, Path.GetFileName(file)));
        foreach (var (fixture, target) in files)
            File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", fixture), Path.Combine(data, target), overwrite: true);
        return folder;
    }

    private sealed class TestEnvironment(string contentRoot) : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "NbJewel.Api.Tests";
        public string EnvironmentName { get; set; } = "Testing";
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = contentRoot;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
