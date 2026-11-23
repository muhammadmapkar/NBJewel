// Role: Exposes anonymous, read-only storefront products and dated metal rates. Product reads
// recheck publication, supported category, metal and ERP completion status on every request.

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NbJewel.Api.Knowledge;
using NbJewel.Api.Models;
using NbJewel.Api.Businesses;
using NbJewel.Api.Jewelry;
using NbJewel.Api.Platform;
using NbJewel.Api.Repositories;
using NbJewel.Api.Storefront;
using System.Text.Json.Serialization;

namespace NbJewel.Api.Controllers;

[ApiController]
[Route("api/storefront")]
[Route("api/shops/{slug}")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PublicCatalogController(IItemRepository items, IPublicationReader publications, IItemImageAssetRepository assets, ItemCutoutPipeline previews, StoreDirectory stores, PortalPolicy policy, ILogger<PublicCatalogController> logger, AutomaticPublicationService? automatic = null) : ControllerBase
{
    private EmptyResult Missing() { Response.StatusCode = 404; return new EmptyResult(); }
    // Explicit DTO prevents ERP status, hallmark IDs, design links, stock and store fields leaking.
    public sealed record PublicProduct(int Id, string Code, string Name, string Category,
        string MetalType, string Purity, decimal GrossWeight, decimal NetWeight,
        string? ImageUrl, StorefrontMetadata? Storefront, ItemPrice? Price, string? PreviewUrl, decimal? PreviewAspect,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? CameraTrimPercent = null);

    [EnableRateLimiting("public-read")]
    [HttpGet("spot-rates")]
    public async Task<IActionResult> GetSpotRates([FromServices] SpotRates spot, CancellationToken ct) => Ok(await spot.ReadAsync(ct));

    [EnableRateLimiting("public-read")]
    [HttpGet("stores")]
    public async Task<IActionResult> GetStores(CancellationToken ct)
    {
        try { var settings = await policy.SettingsAsync(ct); if (settings is null) return Missing(); return Ok((await stores.ReadAsync(ct)).Where(x => int.TryParse(x.Location.Id, out var id) && settings.VisibleBranchIds.Contains(id)).ToArray()); }
        catch (Exception e) when (e is not OperationCanceledException) { logger.LogError(e, "Public catalog stores read failed; answering 503."); return StatusCode(503); }
    }

    [EnableRateLimiting("public-read")]
    [HttpGet("products")]
    public async Task<ActionResult<PagedResult<PublicProduct>>> GetProducts(string? search, string? metal,
        int page = 1, int pageSize = 50, CancellationToken cancellationToken = default, int? storeId = null)
    {
        if (page < 1 || pageSize is < 1 or > 100 || search?.Length > 100 || metal?.Length > 50)
            return BadRequest("Invalid catalog query or paging.");
        try
        {
            var settings = await policy.SettingsAsync(cancellationToken); if (settings is null) return Missing();
            var published = await publications.PublishedItemRevisionsAsync(cancellationToken);
            if (published.Count > 10000) return StatusCode(503);
            var categories = await PublicCatalogPolicy.AllowedCategoriesAsync(items, cancellationToken);
            IReadOnlySet<int>? storeItems = null;
            if (storeId.HasValue) {
                if (!settings.VisibleBranchIds.Contains(storeId.Value) || !(await stores.ReadAsync(cancellationToken)).Any(x => x.Location.Source == "erp" && x.Location.Id == storeId.Value.ToString())) return BadRequest("Unknown store.");
                storeItems = await stores.AvailableItemIdsAsync(storeId.Value, cancellationToken);
            }
            var matches = new List<Item>();
            for (var current = 1; ; current++)
            {
                var batch = await items.SearchItemsAsync(search, null, metal, null, ItemStatusRules.Complete,
                    current, 100, cancellationToken);
                if (batch.TotalCount > 10000) return StatusCode(503);
                matches.AddRange(batch.Items.Where(item => (storeItems is null || storeItems.Contains(item.Id)) && published.ContainsKey(item.Id) && PublicCatalogPolicy.Allows(item, categories) &&
                    (string.IsNullOrWhiteSpace(search) || item.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                        item.Code.Contains(search, StringComparison.OrdinalIgnoreCase))));
                if ((long)current * 100 >= batch.TotalCount) break;
                if (batch.Items.Count == 0) return StatusCode(503);
            }
            var shown = matches.OrderBy(x => x.Id)
                .Skip((int)Math.Min((long)(page - 1) * pageSize, int.MaxValue)).Take(pageSize);
            var products = new List<PublicProduct>();
            foreach (var item in shown)
            {
                var product = await PublicItem(item, categories[item.CategoryId], published[item.Id], cancellationToken, settings.ShowPrices, listPage: true); // the map was just fully verified; only re-read the decision
                if (product is null) return StatusCode(503); // Refresh a coherent snapshot after a concurrent replacement.
                products.Add(product);
            }
            return Ok(new PagedResult<PublicProduct>(products, page, pageSize, matches.Count));
        }
        catch (Exception error) when (error is not OperationCanceledException) { logger.LogError(error, "Public catalog products read failed; answering 503."); return StatusCode(503); }
    }

    [EnableRateLimiting("public-read")]
    [HttpGet("products/{id:int}")]
    public async Task<ActionResult<PublicProduct>> GetProduct(int id, CancellationToken cancellationToken)
    {
        if (id < 1) return NotFound();
        try
        {
            var settings = await policy.SettingsAsync(cancellationToken); if (settings is null) return Missing();
            var published = await publications.PublishedItemRevisionsAsync(cancellationToken);
            if (!published.ContainsKey(id)) return NotFound();
            var item = await items.GetItemAsync(id, cancellationToken);
            var categories = await PublicCatalogPolicy.AllowedCategoriesAsync(items, cancellationToken);
            if (item is null || !PublicCatalogPolicy.Allows(item, categories)) return NotFound();
            var product = await PublicItem(item, categories[item.CategoryId], published[id], cancellationToken, settings.ShowPrices);
            return product is null ? NotFound() : Ok(product);
        }
        catch (Exception error) when (error is not OperationCanceledException) { logger.LogError(error, "Public catalog product read failed; answering 503."); return StatusCode(503); }
    }

    [EnableRateLimiting("public-read")]
    [HttpGet("metal-rates")]
    public async Task<ActionResult<IReadOnlyList<MetalRate>>> GetMetalRates(string? metal, CancellationToken cancellationToken)
    {
        if (metal?.Length > 50) return BadRequest("Invalid metal filter.");
        try
        {
            var settings = await policy.SettingsAsync(cancellationToken); if (settings is null) return Missing();
            if (!settings.ShowPrices) return Ok(new { pricesHidden = true, rates = Array.Empty<MetalRate>() });
            var rates = await items.GetLatestRatesAsync(cancellationToken);
            return Ok(rates.Where(x => PublicCatalogPolicy.AllowedMetal(x.MetalType) &&
                (string.IsNullOrWhiteSpace(metal) || x.MetalType.Equals(metal, StringComparison.OrdinalIgnoreCase))).ToArray());
        }
        catch (Exception error) when (error is not OperationCanceledException) { logger.LogError(error, "Public catalog metal rates read failed; answering 503."); return StatusCode(503); }
    }

    [HttpGet("products/{id:int}/preview")]
    public async Task<IActionResult> GetPreview(int id, string? v, CancellationToken ct)
    {
        try
        {
            if (await policy.SettingsAsync(ct) is null) return Missing();
            var published = await publications.PublishedItemRevisionsAsync(ct);
            if (!published.TryGetValue(id, out var revision) || revision is null || (v is not null && v != revision)) return NotFound();
            var item = await items.GetItemAsync(id, ct);
            if (item is null || !PublicCatalogPolicy.Allows(item, await PublicCatalogPolicy.AllowedCategoriesAsync(items, ct))) return NotFound();
            var bytes = await previews.PreviewAsync(id, ct, revision);
            if (automatic?.Enabled == true && !await automatic.CanExposeAsync(id, revision, ct)) return NotFound();
            return bytes is not null ? File(bytes, "image/png") : NotFound();
        }
        catch (Exception e) when (e is not OperationCanceledException) { logger.LogError(e, "Public catalog preview read failed; answering 503."); return StatusCode(503); }
    }

    private async Task<PublicProduct?> PublicItem(Item item, string category, string? revision, CancellationToken ct, bool showPrices, bool listPage = false)
    {
        var asset = await assets.GetAsync(item.Id, ct);
        if (revision is null || asset is not { State: "ready", QualityReview: "approved" } || asset.RevisionId != revision) return null;
        var prefix = policy.IsPreview ? $"/api/businesses/{policy.Business.Slug}/portal/products"
            : Request.RouteValues.ContainsKey("slug") ? $"/api/shops/{policy.Business.Slug}/products" : "/api/storefront/products";
        var price = showPrices ? await items.GetPriceAsync(item.Id, ct) : null;
        if (automatic?.Enabled == true && !await (listPage ? automatic.StillPublishedAsync(item.Id, revision, ct) : automatic.CanExposeAsync(item.Id, revision, ct))) return null;
        return new(item.Id, item.Code, item.Name, category, item.MetalType, item.Purity,
            item.GrossWt, item.NetWt, item.ImageUrl, item.Storefront, price,
            $"{prefix}/{item.Id}/preview?v={asset.RevisionId}",
            asset is { Width: > 0 } ? (decimal)asset.Height / asset.Width : null,
            category == "necklace" ? await previews.ReadCameraTrimAsync(asset, ct) : null);
    }
}
