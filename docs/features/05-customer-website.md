<!-- Role: Integration guide for the customer website and the settings screen that controls it. -->
# 5. Customer website and its settings

**What it does:** a public shop that shows published items with search, filters, product pages, price breakdown, wishlist and a store map. Staff control the shop name, colours, featured items and visible stores from the ERP, preview a draft and put it online. The ERP also prints a QR code for the shop.

**Needs:** [publish to the website](04-publish-to-website.md).

## Files

| Part | Files |
| --- | --- |
| Website | `customer-tryon/` (a separate Angular app, keep it separate) |
| Catalog calls | `customer-tryon/src/app/catalog/` |
| Pages | `customer-tryon/src/app/pages/` |
| ERP settings and QR screens | `frontend/src/app/features/web-portal/` |
| Public API | `backend/NbJewel.Api/Controllers/PublicCatalogController.cs`, `backend/NbJewel.Api/Controllers/ShopsController.cs`, `backend/NbJewel.Api/Storefront/StoreDirectory.cs` |
| Settings API | `backend/NbJewel.Api/Controllers/PortalController.cs`, `backend/NbJewel.Api/Businesses/PortalService.cs`, `backend/NbJewel.Api/Businesses/PortalPolicy.cs` |
| Table | `docs/storefront-locations-schema.sql` (map pins) |

Website settings and their images are saved as files under `BUSINESS_STORAGE_PATH`, not in SQL.

## Endpoints

| Endpoint | Purpose | Access |
| --- | --- | --- |
| `GET /api/shops/{slug}` | Live shop settings | public |
| `GET /api/shops/{slug}/products` and `/products/{id}` | Published items | public |
| `GET /api/shops/{slug}/products/{id}/preview` | Item image | public |
| `GET /api/shops/{slug}/stores` | Stores and map pins | public |
| `GET /api/shops/{slug}/assets/{id}` | Shop images | public |
| `GET`, `PUT /api/businesses/{slug}/portal/draft` | Edit the draft | `portal.manage` |
| `GET /api/businesses/{slug}/portal/preview`, `/choices`, `/stores` | Draft preview and pick lists | `portal.manage` |
| `POST /api/businesses/{slug}/portal/assets` | Upload shop images | `portal.manage` |
| `POST /api/businesses/{slug}/portal/publish`, `/offline` | Go online or offline | `portal.publish` |

The public endpoints also answer under `/api/storefront/...` for the default shop.

## Add it

1. Set the API address in `customer-tryon/public/storefront-config.json`.
2. Set your shop slug and name in `backend/NbJewel.Api/Businesses/BusinessRegistry.cs`, and the default route in `customer-tryon/src/app/app.config.ts`.
3. Copy the web portal screens into the ERP and set the website address in `frontend/public/portal-config.json`.
4. Host the website and API on one domain. See [hosting](../combined-hosting.md).

**Settings:** `CORS_ORIGINS`, `BUSINESS_STORAGE_PATH`, `PUBLIC_READ_LIMIT_PER_MINUTE` (default 600).
