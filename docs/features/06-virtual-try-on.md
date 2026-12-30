<!-- Role: Integration guide for the camera try-on. -->
# 6. Virtual try-on

**What it does:** the customer opens the camera and sees the necklace or earrings on their face, live. Pieces follow the head, swing, and match the light. The customer can take, save and share a photo. Video stays in the browser and is never sent to the API.

**Needs:** a transparent PNG of the piece. [Photo upload](03-photo-upload-and-cutout.md) makes these.

## Files

| Part | Files |
| --- | --- |
| Page: camera, loop, buttons | `customer-tryon/src/app/pages/tryon.page.ts` |
| Face tracking | `customer-tryon/src/app/tryon/landmark-tracker.ts` |
| Position and size | `customer-tryon/src/app/tryon/overlay-math.ts` |
| Drawing | `customer-tryon/src/app/tryon/jewelry-renderer.ts` |
| Movement and head pose | `customer-tryon/src/app/tryon/physics.ts`, `customer-tryon/src/app/tryon/pose.ts` |
| Necklace crop | `customer-tryon/src/app/tryon/necklace-crop.ts` |
| Tuning sliders (`?tune=1`) | `customer-tryon/src/app/tryon/tuning.ts` |

There is no try-on API and no table. Images come from `GET /api/shops/{slug}/products/{id}/preview`. Staff can turn try-on off, or ask for sign-in first, on each item. Both flags are in the item's `StorefrontJson` column.

## Add it

1. Install `@mediapipe/tasks-vision` 1.1.1.
2. Copy the `tryon` folder and the page.
3. Copy the MediaPipe files into the build. See the `mediapipe/wasm` entry in `customer-tryon/angular.json`.
4. The page reads products through `CatalogService` and `StoreService`. Keep those, or replace them with your own product source that fills the `Product` type in `customer-tryon/src/app/catalog/catalog.models.ts`.
5. Serve the page over HTTPS. Browsers block the camera otherwise, except on localhost.

The face model downloads from Google when the camera opens. To host it yourself, change `FACE_MODEL_URL` in `landmark-tracker.ts`.

**Limits:** flat photos, so no back view. Hair or hands in front of the piece are not detected. Test on real phones before launch.
