<!-- Role: Step-by-step live manager walkthrough of the ERP and the customer shop on localhost, with what to check before and what survives a restart. -->
# Live walkthrough: ERP to shop

Assumed demo flow. Sample data only. Nothing here needs SQL, Docker or a deploy.

## Before the demo

1. Use a Python that has Pillow, numpy and scipy, for example `python3 -m venv /tmp/nbjewel-venv && /tmp/nbjewel-venv/bin/pip install pillow numpy scipy`.
2. Start the API: `CUTOUT_PYTHON_PATH=/tmp/nbjewel-venv/bin/python python3 scripts/run-sample-api.py --customers`. It prints a temporary staff password in that terminal only. Do not save it.
3. Start the ERP: `cd frontend && npm start` (port 4200). Start the shop: `cd customer-tryon && npm start` (port 4300).
4. Start the API right before the demo. Sample mode forgets customers, reservations and item edits when the API restarts. Uploaded photos, approvals and publish choices are kept on disk.

## The flow

1. **ERP, sign in** at `http://localhost:4200` with `sample.staff@nbjewel.invalid` and the printed password.
2. **Metal Rates** (left menu). The sample rates are old and show in red. Enter today's rate for each metal and purity you will show.
3. **Publish a piece.** Inventory, Item Catalog, open a necklace such as NKL-0007, Images tab. Upload a photo from `sample-data/Jewellery Images/public-domain/`, write a short description, tick the quality check, Approve, Confirm publish.
4. **Shop** at `http://localhost:4300/shops/nb-jewel-demo`. The piece appears with its price breakdown. If any shown rate is older than 3 days, a notice says prices are indicative.
5. **Change a rate** in the ERP. Reload the product page. The price moves, and the page says the rate changed from X to Y.
6. **Customer journey.** Sign up in the shop, add the piece to the bag, request a store visit.
7. **ERP, Reservations** (left menu). The request appears with the customer, phone, store, visit date and design.
8. **Stores** page shows the sample stores and map. The gold, silver and platinum strip says unavailable until a metal feed key is configured. That is honest, not a fault.

## Say plainly

- A reservation is a visit request. It does not hold stock or take payment. The store still calls the customer.
- Prices use the newest recorded rate. Staff enter it. There is no automatic daily feed yet.
- Store locations and stock are sample data.
- The link to a real ERP database waits for a sample of their database.

## Not verified here (owner-run)

- The same flow on the Vercel build and the tunnel to the API.
- HTTPS cookies, and which client address the API sees behind Vercel (it decides how the shop read limit and sign-in limit behave).
- The real metal feed key, phone camera try-on, and anything on SQL Server.

## Settings

- `PUBLIC_READ_LIMIT_PER_MINUTE` (API): shop reads allowed per address per minute. Default 600.
- `maxRateAgeDays` in `customer-tryon/public/storefront-config.json`: days before the shop calls a rate old. Default 3.
