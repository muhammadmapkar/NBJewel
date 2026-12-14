// Role: Defines the item, reference-data, stock, pricing, and write request
// contracts used by the API and its swappable repository.

namespace NbJewel.Api.Models;

public sealed class Item
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    // DesignId is the stored link to the design master. DesignCode is read-only, filled from that design.
    public int DesignId { get; set; }
    public string DesignCode { get; set; } = string.Empty;
    public string MetalType { get; set; } = string.Empty;
    public string Purity { get; set; } = string.Empty;
    public decimal GrossWt { get; set; }
    public decimal NetWt { get; set; }
    public decimal StoneWt { get; set; }
    public string MakingType { get; set; } = string.Empty;
    public decimal MakingValue { get; set; }
    public decimal StoneValue { get; set; }
    // Explicit assumed demo percentage, not a tax rate inferred from metal or currency.
    public decimal VatPercent { get; set; }
    public string? Huid { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    // Optional customer-facing copy. Publication and cutout readiness are separate controls.
    public StorefrontMetadata? Storefront { get; set; }
}

// Assumed demo metadata, not confirmed NB Jewel fields. No publication flag lives here.
public sealed record StorefrontMetadata
{
    public string Note { get; init; } = "";
    public string Description { get; init; } = "";
    public string Collection { get; init; } = "";
    public string[] Occasions { get; init; } = [];
    public string[] Stones { get; init; } = [];
    public string Size { get; init; } = "";
    public string? Badge { get; init; }
    public int Popularity { get; init; }
    public DateOnly? AddedOn { get; init; }
    public bool IsSample { get; init; } = true;
    // Seller flag: customers must sign in before trying this piece on. Default is free try-on.
    public bool TryOnRequiresLogin { get; init; }
    // Seller flag: show Try on for this piece. Missing in older stored JSON means on.
    public bool TryOnEnabled { get; init; } = true;
}

public sealed class Category { public int Id { get; set; } public string Name { get; set; } = ""; public int? ParentId { get; set; } }
public sealed class Store { public int Id { get; set; } public string Name { get; set; } = ""; public string City { get; set; } = ""; }
// VariantId is null for items that have no variants (assumed: such items hold stock at item level).
public sealed class StockRecord { public int ItemId { get; set; } public int? VariantId { get; set; } public int StoreId { get; set; } public int OnHand { get; set; } public int Reserved { get; set; } }
public sealed class ItemVariant { public int Id { get; set; } public int ItemId { get; set; } public string Size { get; set; } = ""; public string Color { get; set; } = ""; public string VariantCode { get; set; } = ""; public decimal PriceDelta { get; set; } }
public sealed class MetalRate { public int Id { get; set; } public string MetalType { get; set; } = ""; public string Purity { get; set; } = ""; public decimal RatePerGram { get; set; } public string Currency { get; set; } = "AED"; public DateOnly EffectiveDate { get; set; } }
public sealed record ItemPrice(int ItemId, string Currency, decimal NetWeight, decimal RatePerGram, decimal MetalValue, string MakingType, decimal MakingValue, decimal MakingCharge, decimal TotalPrice, decimal StoneValue = 0, decimal VatPercent = 0, decimal VatAmount = 0, DateOnly? EffectiveDate = null, int? RateId = null, PriceChangeEvidence? Change = null);
// Reprices the same current item inputs at the prior recorded rate; not a historical invoice.
public sealed record PriceChangeEvidence(int? PreviousRateId, decimal? PreviousRatePerGram, DateOnly? PreviousEffectiveDate, decimal? PreviousTotal, decimal? TotalChange, string Explanation);
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
// NetWt is kept in both requests for compatibility, but the API ignores it: net weight is always GrossWt minus StoneWt (see ItemWriteRules).
// Omitted/null Storefront on an update preserves existing metadata for older ERP clients.
// New items always start as Draft, and an update never changes status. Status moves only through the status endpoint.
public sealed record ItemCreateRequest(string Code, string Name, int CategoryId, int DesignId, string MetalType, string Purity, decimal GrossWt, decimal NetWt, decimal StoneWt, string MakingType, decimal MakingValue, string? Huid, string? ImageUrl, StorefrontMetadata? Storefront = null, decimal? StoneValue = null, decimal? VatPercent = null, bool AutoPublishWhenReady = false);
public sealed record ItemUpdateRequest(string Code, string Name, int CategoryId, int DesignId, string MetalType, string Purity, decimal GrossWt, decimal NetWt, decimal StoneWt, string MakingType, decimal MakingValue, string? Huid, string? ImageUrl, StorefrontMetadata? Storefront = null, decimal? StoneValue = null, decimal? VatPercent = null);
public sealed record StatusUpdateRequest(string Status);
// Staff-entered daily rate in the shop's currency (AED unless the sample shop uses another); the date defaults to today. See ItemWriteRules.ValidateRate.
public sealed record MetalRateRequest(string MetalType, string Purity, decimal RatePerGram, DateOnly? EffectiveDate = null);
// Adds Quantity to the on-hand stock for this item, variant, and store.
public sealed record StockAddRequest(int? VariantId, int StoreId, int Quantity);
