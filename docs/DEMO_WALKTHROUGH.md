<!-- Role: Spoken demo script for showing everything built since 6 Nov 2026, with files and lines to show, and the live click order. -->
# NBJewel demo script (work since 6 Nov 2026)

Branch: `feature/customer-storefront`. 55 commits since 6 Nov, plus uncommitted work (77 changed files).
Line numbers are from the working tree on 24 Nov. Re-check if files change.

## One-line pitch

"An ERP for staff and a branded shop for customers. Staff publish a piece once. The customer sees it, with today's price, and reserves it in store."

## Part 1. Talking points, in order

### 1. The ERP feeds a customer shop (13 to 16 Nov)
- Say: "Staff approve a photo. The piece appears in the shop. Staff can pull it back any time."
- Show: `backend/NbJewel.Api/Controllers/PublicCatalogController.cs` (public read side, line 21 and 77).
- Show: `backend/NbJewel.Api/Knowledge/AutomaticPublicationService.cs` (publish rules, lines 33 to 100).
- Commits: `bab3127`, `2f79a37`, `dec6fc1` (published updates and revocation without rebuilds).

### 2. Prices follow the day's gold rate
- Say: "Staff enter the day's rate. Every price in the shop moves. The page shows the old rate and the new one."
- Show: `backend/NbJewel.Api/Repositories/SampleItemRepository.cs:84` (add a rate, with validation).
- Show: `frontend/src/app/features/catalog/metal-rates.component.ts` (the Metal Rates screen).
- Show: `frontend/src/app/core/data/rate-ticker.service.ts`.
- Commits: `0bfeefd`, `f9b9130` (dated rates, matching price explanations).
- Say plainly: "Rates are entered by staff. No automatic feed yet."

### 3. Reserve in store (no online payment)
- Say: "The customer picks a store and a date. Staff see the request in the ERP."
- Show (shop): `customer-tryon/src/app/pages/bag.page.ts:58` (the reserve form).
- Show (API): `backend/NbJewel.Api/Controllers/CustomerPortalController.cs:65` (Reserve).
- Show (ERP): `frontend/src/app/features/reservations/reservations.component.ts` and `backend/NbJewel.Api/Controllers/ReservationsController.cs:20`.
- Say plainly: "A reservation is a visit request. It holds no stock and takes no money."

### 4. Staff access rules
- Say: "Reservations show customer phone numbers. Only staff with stock access can open them."
- Show: `backend/NbJewel.Api/Identity/ErpBoundaryFilter.cs:31-33` (Reservations needs `items.read` and `stock.read`; adding a rate needs all-stores access).
- Show: `frontend/src/app/core/layout/sidebar.component.ts:54` (menu hides what staff cannot use).
- Show: `ReservationsController.cs:23-24` (fails closed with no verdict).

### 5. Safe public reads (commit `29c10fa`)
- Say: "Browsing the shop never writes to the database. The product list check is cheap."
- Show: `PublicCatalogController.cs:77` (list uses the light check) and `:132, :145` (detail uses the full check).
- Show: `AutomaticPublicationService.cs:85` (`CanExposeAsync`, full) and `:100` (`StillPublishedAsync`, light).
- Show: `backend/NbJewel.Api/Program.cs:186-191` (per-address read limit, default 600 per minute).
- Show tests: `AutomaticPublicationStateTests.cs`, `ReservationsHttpTests.cs`, `PublicReadRateLimitTests.cs`.

### 6. Catalog decisions
- Say: "Rings, bangles, watches and bracelets are not sold. The ERP does not list them."
- Show: `frontend/src/app/core/data/http-item-data.service.ts:17` (`HIDDEN_CATEGORIES`). Uncommitted.
- Say: "The shop sells necklaces, earrings and tikka." Show `customer-tryon/src/app/catalog/catalog.models.ts:8`.
- Say: "Product photos are bigger." Show `customer-tryon/src/app/ui/product-card.component.ts:36` (square card, 6px margin, was 4:5 and 14px).
- Say: "16 of 18 demo products are imported in sample mode." Show `sample-data/Jewellery Images/demo-import.json` (18 products) and `scripts/import-erp-demo.py` (`--sample`). Commit `fb8d2e7` uses the original photos.

### 7. Virtual try-on, owner option
- Say: "Owners control try-on from the ERP. Necklace placement is tuned and clasps are hidden."
- Show: `frontend/src/app/features/tryon/owner-jewelry.component.ts` (uses staff sign-in; the old owner PIN is gone, see `docs/portal-upgrades.md`).
- Show: `customer-tryon/src/app/pages/tryon.page.ts`.
- Commits: `6d1c005`, `0f849ce`, `ba5f524`, `a22ab2d`.

### 8. Multiple businesses, one platform (15 to 16 Nov)
- Say: "Each business has its own data, its own shop address, and its own settings."
- Show: `backend/NbJewel.Api/Businesses/BusinessStorage.cs`, `customer-tryon/src/app/catalog/catalog.service.ts`.
- Show: ERP Web Portal editor, with draft preview. Commits `b5ffeee`, `4555a79`, `15acaff`.
- Shop address: `/shops/nb-jewel-demo`.

### 9. Hosting
- Say: "One command starts the public demo. It runs at zero cost."
- Show: `scripts/run-public-demo.py`, `render.yaml`, `docs/combined-hosting.md`. Commits `aed04c5`, `17641b7`.

## Part 2. Say plainly at the end

- Sample data only. Customers, reservations and edits reset when the API restarts.
- No payment. No automatic gold feed. No chatbot on the shop yet.
- Real ERP link waits for a sample of their database.
- Not checked: Vercel build, phone camera try-on, SQL Server.
- 8 backend tests fail: `SampleIdentityRuntimeTests`. Do not run the full test suite on screen.

## Part 3. Live demo order

Before the call. Start the API right before the demo.

```bash
cd /Users/muhammadnazirahmedmapkar/Documents/NBJewel
python3 -m venv /tmp/nbjewel-venv && /tmp/nbjewel-venv/bin/pip install pillow numpy scipy
CUTOUT_PYTHON_PATH=/tmp/nbjewel-venv/bin/python python3 scripts/run-sample-api.py --customers
```

The API prints a temporary staff password. Keep that tab open. Do not save it. Then two more tabs:

```bash
cd frontend && npm start          # ERP, port 4200
cd customer-tryon && npm start    # shop, port 4300
```

Optional, to fill the shop: `python3 scripts/import-erp-demo.py --sample` (dry run by default; check `--help` for the apply flag).

Click path:
1. ERP `http://localhost:4200`. Sign in as `sample.staff@nbjewel.invalid` with the printed password.
2. Left menu. Point out: Reservations, Metal Rates. Point out: no rings, bangles, watches or bracelets in Item Catalog.
3. Metal Rates. Enter today's gold 22K rate. Old rates show in red.
4. Inventory, Item Catalog. Open a necklace (for example NKL-0007), Images tab. Upload a photo from `sample-data/Jewellery Images/public-domain/`. Add description, tick quality check, Approve, Confirm publish.
5. Shop `http://localhost:4300/shops/nb-jewel-demo`. Show the product card (big photo) and the price breakdown.
6. Back in the ERP, change the rate. Reload the product page. Price moves, and the page says the rate changed.
7. Shop: sign up, add to bag, reserve in store (name, phone, store, date).
8. ERP, Reservations. The request is there with customer, phone, store, date, design.
9. Shop, Try-on on a necklace (camera). Fallback: show the owner try-on page `/owner/jewelry` in the ERP.
10. Shop Stores page. Say: "Metal strip shows unavailable until a feed key is set. That is honest, not a bug."

If something breaks: restart the API, sign in again, redo step 4.

Fuller steps: `docs/demo-walkthrough.md`.
