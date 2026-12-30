// Role: Defines the swappable item data boundary. SampleItemRepository (JSON,
// memory only) and SqlItemRepository (SQL Server) both implement it.
// Implementations throw DomainValidationException for bad input, including an
// unknown status. Any known status can be set from any other (assumed).

using NbJewel.Api.Models;

namespace NbJewel.Api.Repositories;

public interface IItemRepository
{
    Task<PagedResult<Item>> SearchItemsAsync(string? search, int? categoryId, string? metal, string? purity, string? status, int page, int pageSize, CancellationToken cancellationToken);
    Task<Item?> GetItemAsync(int id, CancellationToken cancellationToken);
    Task<IReadOnlyList<StockRecord>> GetStockAsync(int itemId, CancellationToken cancellationToken);
    // Stock rows for several items at once. The default asks one item at a time; SqlItemRepository overrides it with one query per chunk.
    async Task<IReadOnlyList<StockRecord>> GetStockForItemsAsync(IReadOnlyCollection<int> itemIds, CancellationToken cancellationToken)
    {
        var rows = new List<StockRecord>();
        foreach (var id in itemIds.Distinct()) rows.AddRange(await GetStockAsync(id, cancellationToken));
        return rows;
    }
    // Read-only. Stock rows whose available quantity (on hand minus reserved) is below the threshold.
    Task<IReadOnlyList<StockRecord>> GetLowStockAsync(int threshold, CancellationToken cancellationToken);
    Task<IReadOnlyList<ItemVariant>> GetVariantsAsync(int itemId, CancellationToken cancellationToken);
    Task<ItemPrice?> GetPriceAsync(int itemId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Category>> GetCategoriesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<Store>> GetStoresAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<Design>> GetDesignsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<MetalRate>> GetLatestRatesAsync(CancellationToken cancellationToken);
    // Records a new rate (newest date wins, higher id wins a tie). Throws DomainValidationException for an unknown metal/purity or a bad rate.
    Task<MetalRate> AddRateAsync(MetalRateRequest request, CancellationToken cancellationToken);
    Task<Item> CreateAsync(ItemCreateRequest request, CancellationToken cancellationToken);
    Task<Item?> UpdateAsync(int id, ItemUpdateRequest request, CancellationToken cancellationToken);
    Task<Item?> UpdateStatusAsync(int id, string status, CancellationToken cancellationToken);
    // Adds stock and returns the new on-hand record. Returns null when the item does not exist.
    Task<StockRecord?> AddStockAsync(int itemId, StockAddRequest request, CancellationToken cancellationToken);
}
