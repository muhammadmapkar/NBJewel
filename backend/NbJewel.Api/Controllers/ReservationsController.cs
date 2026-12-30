// Role: Read-only list of customers' reservation requests for ERP staff, limited to the staff member's own business and stores.
// A request is not a stock hold or a payment: the store still confirms the visit.
using Microsoft.AspNetCore.Mvc;
using NbJewel.Api.Businesses;
using NbJewel.Api.Identity;
using NbJewel.Api.Repositories;
using NbJewel.Api.Storefront;
namespace NbJewel.Api.Controllers;

[ApiController]
[Route("api/reservations")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ReservationsController(CustomerPortal portal, IItemRepository items, BusinessContext business) : ControllerBase
{
    private const int MaxRows = 200;
    public sealed record ReservationItem(string Id, string Code, string Name);
    public sealed record ReservationRow(string Reference, string Customer, string Phone, string Store, string StoreId, string VisitDate, DateTimeOffset RequestedAt, string Status, IReadOnlyList<ReservationItem> Items);
    public sealed record ReservationList(IReadOnlyList<ReservationRow> Reservations, int Skipped, bool Truncated);

    [HttpGet]
    public async Task<ActionResult<ReservationList>> List(CancellationToken ct)
    {
        var access = HttpContext.Items["ErpAccess"] as AccountAccess;
        if (access is null) return Forbid(); // fail closed: never list every store without the boundary filter's verdict
        var slug = business.Business?.Slug ?? throw new InvalidOperationException("Business context is missing.");
        var (all, skipped) = await portal.ListReservationsAsync(slug, ct);
        // Same store rule as /api/stores: staff limited to some stores see only those stores' requests.
        var visible = all.Where(x => access.AllStores || (int.TryParse(x.StoreId, out var store) && access.StoreIds.Contains(store))).ToList();
        var shown = visible.Take(MaxRows).ToList();
        var names = new Dictionary<int, ReservationItem>();
        foreach (var id in shown.SelectMany(x => x.Items).Distinct())
        {
            if (!int.TryParse(id, out var number)) continue;
            if (await items.GetItemAsync(number, ct) is { } item) names[number] = new(id, item.Code, item.Name);
        }
        ReservationItem Describe(string id) => int.TryParse(id, out var n) && names.TryGetValue(n, out var found) ? found : new(id, id, "Item no longer in the catalog");
        return Ok(new ReservationList(shown.Select(x => new ReservationRow(x.Reference, x.Name, x.Phone, x.Branch, x.StoreId, x.Date, x.CreatedAt, x.Status, x.Items.Select(Describe).ToList())).ToList(), skipped, visible.Count > MaxRows));
    }
}
