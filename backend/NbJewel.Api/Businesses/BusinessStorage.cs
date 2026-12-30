// Role: Resolves per-business partitions. Sample mode uses one folder per shop; SQL mode uses one database per shop.
using System.Collections.Concurrent;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NbJewel.Api.Jewelry;
using NbJewel.Api.Knowledge;
using NbJewel.Api.Repositories;
namespace NbJewel.Api.Businesses;

public sealed record DefaultCutoutOptions(ItemCutoutOptions Value);
public sealed record BusinessPartition(IItemRepository Items, IItemImageAssetRepository Assets, ItemCutoutOptions Cutout, FileProductPublicationStore Publications, ItemCutoutPipeline Pipeline);
public sealed class BusinessStorage(IConfiguration configuration, IWebHostEnvironment environment, BusinessRegistry registry, DefaultCutoutOptions defaults)
{
    private readonly ConcurrentDictionary<string, Lazy<BusinessPartition>> partitions = new();
    private readonly string databasePrefix = "business-knowledge-" + Guid.NewGuid().ToString("N");
    public bool Sql => string.Equals(configuration["Repository:Provider"], "Sql", StringComparison.OrdinalIgnoreCase);
    public void Validate()
    {
        var provider = configuration["Repository:Provider"];
        if (!string.IsNullOrWhiteSpace(provider) && !string.Equals(provider, "Sample", StringComparison.OrdinalIgnoreCase) && !Sql) throw new InvalidOperationException("Unknown repository provider.");
        if (Sql && string.IsNullOrWhiteSpace(configuration["NBJEWEL_SQL_CONNECTION"])) throw new InvalidOperationException("SQL repository connection is not configured.");
    }
    // The demo shop keeps the configured database. Every other shop gets its own database with the same tables,
    // named after the demo one, for example NBJewelDemo_sample_wholesale. Its rows can never mix with another shop's.
    public static string ShopDatabase(string demoDatabase, string slug) => slug == BusinessRegistry.DemoSlug ? demoDatabase : $"{demoDatabase}_{slug.Replace('-', '_')}";
    public static string ShopConnection(string connection, string slug)
    {
        var builder = new SqlConnectionStringBuilder(connection);
        if (string.IsNullOrWhiteSpace(builder.InitialCatalog)) throw new InvalidOperationException("SQL connections need a database name.");
        builder.InitialCatalog = ShopDatabase(builder.InitialCatalog, slug);
        return builder.ConnectionString;
    }
    // Catalog, image assets, store locations and publication intents.
    public string SqlConnection(Business business) => ShopConnection(configuration["NBJEWEL_SQL_CONNECTION"]!, business.Slug);
    public string Root(Business business)
    {
        if (registry.Find(business.Slug) != business) throw new InvalidOperationException("Unknown business partition.");
        var root = configuration["BUSINESS_STORAGE_PATH"] ?? Path.Combine(environment.ContentRootPath, "App_Data", "businesses");
        return Path.Combine(Path.GetFullPath(root), business.Slug);
    }
    public string SampleDirectory(Business business)
    {
        var root = Directory.Exists(Path.Combine(environment.ContentRootPath, "sample-data")) ? Path.Combine(environment.ContentRootPath, "sample-data") : Path.Combine(AppContext.BaseDirectory, "sample-data");
        return business.Slug == BusinessRegistry.DemoSlug ? root : Path.Combine(root, "businesses", business.Slug);
    }
    public string? DirectoryPath(Business business) => business.Slug == BusinessRegistry.DemoSlug ? configuration["STOREFRONT_STORES_PATH"] : Path.Combine(SampleDirectory(business), "store-locations.json");
    public BusinessPartition For(Business business)
    {
        Validate();
        if (registry.Find(business.Slug) != business) throw new InvalidOperationException("Business partition unavailable.");
        return partitions.GetOrAdd(business.Slug, _ => new Lazy<BusinessPartition>(() => Create(business))).Value;
    }
    private BusinessPartition Create(Business business)
    {
        var options = business.Slug == BusinessRegistry.DemoSlug ? defaults.Value : defaults.Value with { StoragePath = Path.Combine(Root(business), "item-assets") };
        IItemRepository items = Sql ? new SqlItemRepository(SqlConnection(business)) : new SampleItemRepository(SampleDirectory(business), options, allowEmpty: business.Slug != BusinessRegistry.DemoSlug);
        IItemImageAssetRepository assets = Sql ? new SqlItemImageAssetRepository(new DbContextOptionsBuilder<ItemAssetDatabase>().UseSqlServer(SqlConnection(business)).Options) : new FileItemImageAssetRepository(options);
        return new(items, assets, options, new FileProductPublicationStore(options), new ItemCutoutPipeline(items, assets, options));
    }
    public KnowledgeDatabase Knowledge(DbContextOptions<KnowledgeDatabase> original, Business business)
    {
        Validate();
        if (registry.Find(business.Slug) != business) throw new InvalidOperationException("Business partition unavailable.");
        if (business.Slug == BusinessRegistry.DemoSlug) return new(original);
        var platform = configuration["AI_PLATFORM_CONNECTION"] ?? configuration["NBJEWEL_IDENTITY_CONNECTION"];
        return new(Sql && !string.IsNullOrWhiteSpace(platform)
            ? new DbContextOptionsBuilder<KnowledgeDatabase>().UseSqlServer(ShopConnection(platform, business.Slug)).Options
            : new DbContextOptionsBuilder<KnowledgeDatabase>().UseInMemoryDatabase(databasePrefix + ":" + business.Slug).Options);
    }
    public static Business Current(IServiceProvider services)
    {
        var http = services.GetRequiredService<IHttpContextAccessor>().HttpContext;
        // Explicit host/test preparation adopts the demo; web requests must resolve before controller construction.
        return services.GetRequiredService<BusinessContext>().Business is { } bound ? bound
            : http is null ? services.GetRequiredService<BusinessRegistry>().Find(BusinessRegistry.DemoSlug)!
            : http.RequestServices.GetRequiredService<BusinessContext>().Business ?? throw new InvalidOperationException("Business context is missing.");
    }
}
