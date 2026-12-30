<!-- Role: Integration guide for the ERP item catalog, stock and status screens. -->
# 1. Item catalog and stock

**What it does:** staff search and filter items, add and edit them, change status, see variants, add stock per store, and print an item tag. Skip this feature if your ERP already has these screens.

## Files

| Part | Files |
| --- | --- |
| Angular screens | `frontend/src/app/features/catalog/` (routes in `frontend/src/app/features/catalog/catalog.routes.ts`) |
| API | `backend/NbJewel.Api/Controllers/ItemsController.cs`, `backend/NbJewel.Api/Controllers/ReferenceDataController.cs` |
| Rules | `backend/NbJewel.Api/Models/ItemWriteRules.cs`, `backend/NbJewel.Api/Models/ItemStatusRules.cs`, `backend/NbJewel.Api/Models/StockRules.cs` |
| Tables | `docs/item_catalog_schema.sql` |

## Endpoints

| Endpoint | Purpose | Permission |
| --- | --- | --- |
| `GET /api/items` | Search and filter, with paging | `items.read`, `prices.read`, `status.read` |
| `GET /api/items/{id}` | One item | same |
| `POST /api/items`, `PUT /api/items/{id}` | Add, edit | also `items.write` |
| `PATCH /api/items/{id}/status` | Change status | `items.read`, `prices.read`, `status.read`, `status.write` |
| `GET /api/items/{id}/variants` | Sizes and colours | `items.read`, `prices.read` |
| `GET /api/items/{id}/stock` | Stock per store | `items.read`, `stock.read` |
| `POST /api/items/{id}/stock` | Add stock | `items.read`, `stock.read`, `stock.write` |
| `GET /api/categories`, `/api/stores`, `/api/designs` | Dropdown lists | `reference.read` |
| `GET /api/stock/low?threshold=2` | Low stock list | `reference.read`, `stock.read` |

## Add it

1. Finish the [shared base](00-shared-base.md).
2. Copy the catalog folder and add `CATALOG_ROUTES` to your routes.
3. Provide `ItemDataService` the way `frontend/src/app/app.config.ts` does.
4. Copy the two controllers, or point `frontend/src/app/core/data/http-item-data.service.ts` at your existing endpoints.

**Settings:** none beyond the data source.
