<!-- Role: Integration guide for item photo upload, background removal and AI photo descriptions. -->
# 3. Photo upload and background removal

**What it does:** staff upload an item photo in the ERP. The API removes the background and shows a preview. Staff check it and approve or reject it. For necklaces they can also set the cut line used by the camera try-on. Gemini can suggest a name and description, which staff edit before saving.

Works for necklaces and earrings, PNG or JPG, up to 5 MB. Light, plain backgrounds give the best result.

## Files

| Part | Files |
| --- | --- |
| Angular panel | `frontend/src/app/features/catalog/storefront-panel.component.ts`, `frontend/src/app/core/data/storefront-admin.service.ts` |
| Shared crop helper | `customer-tryon/src/app/tryon/necklace-crop.ts` (the panel imports it, so copy it and fix the import path) |
| API | `backend/NbJewel.Api/Controllers/ItemImagesController.cs` |
| Processing | `backend/NbJewel.Api/Jewelry/ItemCutoutPipeline.cs`, `backend/NbJewel.Api/Jewelry/UploadValidator.cs`, `scripts/cutout-jewelry.py` |
| AI description | `backend/NbJewel.Api/Jewelry/JewelryVisionClient.cs` |
| Storage | `backend/NbJewel.Api/Repositories/IItemImageAssetRepository.cs`, `backend/NbJewel.Api/Repositories/SqlItemImageAssetRepository.cs`, `backend/NbJewel.Api/Repositories/ItemAssetDatabase.cs` |
| Table | `docs/item-image-assets-schema.sql` (`ItemImageAsset`) |

Image files stay on disk. SQL stores the revision, checksum and review state.

## Endpoints

All need `items.read`, `prices.read`, `status.read` and access to all stores.

| Endpoint | Purpose | Extra permission |
| --- | --- | --- |
| `GET /api/items/{itemId}/image` | Current image and review state | none |
| `POST /api/items/{itemId}/image` | Upload | `items.write` |
| `GET /api/items/{itemId}/image/preview` | Preview file | none |
| `POST /api/items/{itemId}/image/camera-trim` | Necklace cut line | `items.write` |
| `POST /api/items/{itemId}/image/analyze` | AI description | `items.write` |
| `POST /api/items/{itemId}/image/review` | Approve or reject | `items.write`, `knowledge.manage` |

## Add it

1. Install Python 3 with `numpy`, `scipy` and `pillow` on the API server.
2. Copy the API files and keep the `cutout-jewelry.py` entry from `backend/NbJewel.Api/NbJewel.Api.csproj`, so the script ships with the API.
3. Create the `ItemImageAsset` table.
4. Set a storage folder that is backed up.
5. Add the panel to your item detail page.

**Settings:** `CUTOUT_PYTHON_PATH`, `ITEM_ASSET_STORAGE_PATH`, and optionally `GEMINI_ERP_API_KEY` with `GEMINI_ERP_MODEL`.
