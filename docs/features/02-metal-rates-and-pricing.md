<!-- Role: Integration guide for metal rates, price calculation and the live market reference. -->
# 2. Metal rates and pricing

**What it does:** staff enter today's rate per metal and purity, and every price recalculates from it. Item pages show the full breakdown and why the price changed. A live market reference can also be shown. It never changes selling prices.

## Files

| Part | Files |
| --- | --- |
| Angular screen | `frontend/src/app/features/catalog/metal-rates.component.ts` |
| Rates in the top bar | `frontend/src/app/core/data/rate-ticker.service.ts` |
| Price calculation | `backend/NbJewel.Api/Models/ItemPricing.cs` |
| API | `backend/NbJewel.Api/Controllers/ReferenceDataController.cs`, `backend/NbJewel.Api/Controllers/ItemsController.cs` |
| Market reference | `backend/NbJewel.Api/Storefront/SpotRates.cs`, `customer-tryon/src/app/ui/market-rates.component.ts` |
| Table | `MetalRate` in `docs/item_catalog_schema.sql` |

## Endpoints

| Endpoint | Purpose | Permission |
| --- | --- | --- |
| `GET /api/metal-rates/latest` | Latest rates | `reference.read`, `prices.read` |
| `POST /api/metal-rates` | Record a rate | `reference.read`, `prices.read`, `items.write`, all stores |
| `GET /api/items/{id}/price` | Price breakdown | `items.read`, `prices.read` |
| `GET /api/shops/{slug}/metal-rates` | Rates on the website | public |
| `GET /api/shops/{slug}/spot-rates` | Market reference | public |

## Add it

1. If your ERP already prices items, return your own result from `GetPriceAsync` in your `IItemRepository` class. Otherwise copy `ItemPricing.cs`.
2. Copy the Metal Rates screen and its route.
3. For the market reference, register `SpotRates` as `Program.cs` does and set the key.

**Settings:** `METAL_RATES_API_KEY` (GoldAPI.io, optional).
