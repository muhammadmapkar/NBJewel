<!-- Role: The parts every feature relies on, and how to connect them to an existing ERP. Read this first. -->
# 0. Shared base (read first)

Every feature reads items, stock and prices through one interface. If your ERP already has these screens and tables, you do not need ours. You write one class that maps your data to this interface, and the features work on top of it.

## The one class to write

`backend/NbJewel.Api/Repositories/IItemRepository.cs` lists what the features need: search items, get one item, stock, variants, price, categories, stores, designs, metal rates, and the writes.

1. Create a class in your API that implements `IItemRepository` and reads your own tables or services.
2. Return it from `Create` in `backend/NbJewel.Api/Businesses/BusinessStorage.cs`, where `SqlItemRepository` or `SampleItemRepository` is chosen today.
3. If your ERP must stay read-only for these features, let the write methods refuse.

Working examples: `backend/NbJewel.Api/Repositories/SqlItemRepository.cs` (SQL Server) and `backend/NbJewel.Api/Repositories/SampleItemRepository.cs` (JSON files).

## Shared files

| Need | Files |
| --- | --- |
| Item, stock, price and rate shapes | `backend/NbJewel.Api/Models/` |
| Price rule | `backend/NbJewel.Api/Models/ItemPricing.cs` |
| Startup and service registration | `backend/NbJewel.Api/Program.cs` |
| Which shop a request belongs to | `backend/NbJewel.Api/Businesses/` |
| Staff app data calls | `frontend/src/app/core/data/`, `frontend/src/app/core/models/` |
| Staff app API address | `frontend/src/environments/environment.ts` |
| Customer website API address | `customer-tryon/public/storefront-config.json` |

Catalog tables: `docs/item_catalog_schema.sql` (`Category`, `Metal`, `Purity`, `Store`, `Design`, `Item`, `ItemVariant`, `ItemImage`, `StockByStore`, `MetalRate`). Compare them with your own tables. Do not run this file on a live ERP database.

## Assumed rules to check

These were assumed for the demo and are not confirmed by NB Jewel:

- Price = net weight x latest rate, plus making charge (per gram, percent or flat), plus stones, plus VAT.
- Item status is Draft, With Smith, Received or Complete. Any status can change to any other. Only Complete items can go on the website.
- Available stock = on hand minus reserved.
- The website accepts categories named exactly `Necklaces` and `Earrings`, in gold, silver or platinum. Change this in `backend/NbJewel.Api/Models/PublicCatalogPolicy.cs`.
