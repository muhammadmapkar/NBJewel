<!-- Role: Integration guide for publishing ERP items to the customer website. -->
# 4. Publish to the website

**What it does:** nothing in the ERP is public until staff publish it. An item can be published when it is Complete and has a website description, a price and an approved photo. Unpublishing removes it from the website. Staff can also ask for an item to publish itself as soon as it is ready.

**Needs:** [photo upload](03-photo-upload-and-cutout.md).

## Files

| Part | Files |
| --- | --- |
| Angular | the same panel as feature 3, `frontend/src/app/features/catalog/storefront-panel.component.ts` |
| API | `backend/NbJewel.Api/Controllers/KnowledgeController.cs` (the `products` endpoints) |
| Readiness check | `backend/NbJewel.Api/Knowledge/ProductReadiness.cs`, `backend/NbJewel.Api/Models/PublicCatalogPolicy.cs` |
| Publish and unpublish | `backend/NbJewel.Api/Knowledge/KnowledgeService.cs`, `backend/NbJewel.Api/Knowledge/KnowledgeDatabase.cs` |
| Automatic publishing | `backend/NbJewel.Api/Knowledge/AutomaticPublicationService.cs`, `backend/NbJewel.Api/Knowledge/SqlAutomaticPublicationStore.cs` |
| Tables | `AiPublicationProducts` in `docs/platform-schema.sql`, `docs/automatic-publication-schema.sql` |

## Endpoints

All need `knowledge.manage` and access to all stores.

| Endpoint | Purpose |
| --- | --- |
| `GET /api/ai/knowledge/products/{itemId}` | Is it published? |
| `POST /api/ai/knowledge/products/{itemId}/publish` | Publish. Body: `confirm`, `assetRevisionId` |
| `POST /api/ai/knowledge/products/{itemId}/revoke` | Remove from the website. Body: `confirm` |
| `POST /api/ai/knowledge/products/{itemId}/automatic` | Turn automatic publishing on or off |
| `GET /api/ai/knowledge/products/capabilities` | What this server allows |

## Add it

1. Create the tables above.
2. Copy the API files and register them as `Program.cs` does.
3. Adjust `PublicCatalogPolicy.cs` to your category names and statuses.

**Settings:** `AI_PLATFORM_CONNECTION` (falls back to `NBJEWEL_IDENTITY_CONNECTION`), `AutoPublication__Enabled` (off by default).
