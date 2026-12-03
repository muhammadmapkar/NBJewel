// Role: Shares the exact item, copy, price and manually reviewed image gate between manual and automatic publication.
using NbJewel.Api.Jewelry;
using NbJewel.Api.Models;
using NbJewel.Api.Repositories;
namespace NbJewel.Api.Knowledge;

public sealed record PublicationReadiness(bool Ready, string Reason, string? AssetRevisionId = null);
public sealed class ProductReadiness(IItemRepository items, IItemImageAssetRepository assets, ItemCutoutPipeline previews)
{
    public async Task<PublicationReadiness> EvaluateAsync(int id, CancellationToken ct)
    {
        var item=await items.GetItemAsync(id,ct);
        if(item is null) return new(false,"item_missing");
        if(!PublicCatalogPolicy.Allows(item,await PublicCatalogPolicy.AllowedCategoriesAsync(items,ct))) return new(false,"complete_supported_item_required");
        if(string.IsNullOrWhiteSpace(item.Storefront?.Description)) return new(false,"storefront_description_required");
        if(await items.GetPriceAsync(id,ct) is null) return new(false,"price_required");
        var asset=await assets.GetAsync(id,ct);
        if(asset is not {State:"ready"}) return new(false,"ready_preview_required");
        if(asset.QualityReview!="approved") return new(false,"manual_approval_required",asset.RevisionId);
        if(await previews.PreviewAsync(id,ct,asset.RevisionId) is null) return new(false,"preview_unavailable",asset.RevisionId);
        return new(true,"ready",asset.RevisionId);
    }
}
