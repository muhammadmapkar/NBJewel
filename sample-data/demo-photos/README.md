<!-- Role: Explains the per-shop demo photo folders for the Joyalukkas (demo) gold company and where the photos come from. -->
# Demo photos for the gold company

One gold company, Joyalukkas (demo), with three shops. The ERP is still NB Jewel. Each shop has its own folder:

| Folder | Shop (ERP branch) | Item codes |
| --- | --- | --- |
| `shop-1-chennai` | Chennai T. Nagar, branch 1 | `MAA-...` |
| `shop-2-bangalore` | Bangalore Commercial Street, branch 2 | `BLR-...` |
| `shop-3-dubai` | Dubai Gold Souk, branch 3 | `DXB-...` |

Inside each shop folder:

- `on-website`: already published. `scripts/run-sample-api.py --demo-shops` uploads, approves and publishes these, so they are on the website when the demo starts.
- `demo-upload`: upload these live in the ERP to show where a piece goes. Each file name starts with its ERP item number. Open that item (it is stocked only in this shop's branch), Images tab, upload the photo, approve and publish it, and the piece appears on the website. On Stores Map, Browse this store for that shop lists it.
- `not-on-website-yet`: bangles, nose rings and forehead pieces (tikka). They exist as ERP items, but the website shows only necklaces and earrings for now, so they stay in the ERP.

`manifest.json` lists every photo with its shop, folder, ERP item, museum page, download link and SHA-256.

## Source and licence

Every photo is from The Metropolitan Museum of Art Open Access collection, downloaded on 2026-12-12. Each object's museum record reported `isPublicDomain=true`. The Met releases these images under CC0: https://www.metmuseum.org/about-the-met/policies-and-documents/open-access

These are museum objects, not Joyalukkas or NB Jewel stock. Names, weights, purity, prices and stock are assumed demo values. The museum photos were picked because the existing cutout removes their light background, but cutout quality still needs a manual look in the ERP review step.

Joyalukkas is a real company. This demo is not its website and uses no Joyalukkas logo or artwork. The shop name always carries "(demo)", and the public Vercel run shows a made-up name instead (see `publicName` in `sample-data/demo-shops.json`).
