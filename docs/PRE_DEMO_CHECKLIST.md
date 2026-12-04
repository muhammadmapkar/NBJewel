<!-- Role: Short checklist to run through before each live manager demo, based on a full local test run on 2026-12-04. -->
# Pre-demo checklist

Run this about 30 minutes before the demo. Use `docs/DEMO_TEST_GUIDE.md` for the three-shop SQL and Vercel walkthrough with all links, and `docs/DEMO_USAGE_SCRIPT.md` for the click-by-click demo.

## 1. Setup (do these or the demo looks broken)

- [ ] Start the API with `python3 scripts/run-sample-api.py --demo-shops` (three shops, see section 2), or `--customers` for the single demo shop. Copy the passwords from that terminal.
- [ ] Start the ERP (`cd frontend && npm start`) and the shop (`cd customer-tryon && npm start`).
- [ ] ERP and shop can now be open in the same browser at the same time. A customer signing in or out on the shop no longer logs staff out of the ERP (fixed 2026-12-04). Restart the API after pulling this fix.
- [ ] In the ERP, Metal Rates: set **all five** rates (Gold 24K, 22K, 18K, Silver 925, Platinum 950) to today. If even one is old, the shop shows a yellow "rate recorded 65 days ago" warning on every page.
- [ ] Open the shop and check it isn't empty. It can start empty after an API restart. Publish at least two necklaces before the demo (Images tab: description, Save storefront details, tick "I checked", Approve, Confirm publish). NKL-0007 already has a photo stored.
- [ ] Pick photos that match the metal. A silver-looking photo on a 22K gold item will get noticed.

## 2. Three demo shops: Dubai, Chennai, Bangalore (tested 2026-12-04, works)

- [ ] Start the API with `python3 scripts/run-sample-api.py --demo-shops` (this also turns on customer sign-up). Wait for the "Demo shops" block in that terminal: it lists 3 owner emails, 3 passwords and each shop's website. Every shop line should say `Setup: ready`. Passwords change on every restart.
- [ ] Sign in to the ERP as one owner. The top bar shows that shop's name, and Item Catalog shows only that shop's pieces (DXB, MAA or BLR codes).
- [ ] Sidebar, Web Portal: click the gold "Open my website" button. That shop's website opens in a new tab.
- [ ] Sidebar, Shop QR: shows the QR code and link for that shop, with Open website and Download QR buttons.
- [ ] On each website, some pieces say "Try on" (free) and some say "Sign in to try on" (flagged). Dubai: Emerald Drop Necklace and Gold Bird Crescent Earrings. Chennai: Gold Fringe Choker. Bangalore: Silver Floral Collar.
- [ ] Chennai and Bangalore show prices in INR; Dubai in AED. Metal Rates in the ERP shows each shop's own currency.
- [ ] Item 1 in Chennai and Bangalore has no photo on purpose (its museum photo has a grey background the cutout can't remove). Use it to show a live upload and publish, with a photo on a white background.
- Say: "Each owner sees only their own shop. Their website, QR code, prices and try-on rules all come from their ERP."
- The QR code holds a `localhost` link, so a phone scan won't open it. Phones need the hosted (Vercel) address. Show the QR, then click Open website.
- The shop flags live in `sample-data/businesses/<shop>/items.json`, so they come back after every restart.

## 3. Exclusive piece flag (tested, works)

- [ ] ERP, item, Images tab: tick "Exclusive piece: customers must sign in to try it on", then Save storefront details. The item stays published.
- [ ] Shop, logged out: that piece's button says "Sign in to try on". Other pieces say "Try on".
- [ ] Click "Sign in to try on": the box says "This is an exclusive piece..." Sign up or log in, and the camera opens for that piece.
- [ ] Close the box with X: the customer stays where they were and no camera opens.
- [ ] Inside the camera screen, tapping the thumbnail of an exclusive piece also asks for sign-in.
- [ ] Untick it in the ERP and save: after a shop refresh the piece is free again.
- Say: "The shop decides which pieces are exclusive. Exclusive pieces turn try-on into a sign-up."
- Note: the flag is lost when the API restarts (sample mode keeps item text in memory). Tick it live during the demo.

## 4. Main flow (tested on 2026-12-04, works)

- [ ] Change the Gold 22K rate, reload the product page: the price changes and says which rate it used.
- [ ] Add to bag, sign up, then request a visit: you get a reference like `NBJ-XXXXXXXX`.
- [ ] ERP Reservations shows that request with name, phone, store and date, without signing in again.
- [ ] Shop Stores page lists 3 sample stores.

## 5. Check yourself, not checked in my test browser

- [ ] **Camera try-on in Chrome** on the demo laptop: allow the camera, check that the necklace sits right, and check that the back chain is hidden. On a phone the camera needs https, so use the laptop unless the Vercel link is ready.
- [ ] **Stores map** shows OpenStreetMap tiles. It needs internet. It was blank in my test browser, which blocks outside pages.
- [ ] If you plan to show the Vercel link, open it once before the demo.

## 6. Known rough edges (avoid or explain)

- ERP "Try-On Jewelry" page (`/owner/jewelry`): 6 of 7 sample photos are broken (the images are missing from the local sample folder). Don't use it as the camera fallback without fixing it.
- Bag shows "Includes VAT AED 0.00" because sample items have no VAT set. Say VAT is configured per shop, or set a VAT value on the item first.
- The gold/silver/platinum strip at the top says "Live market feed unavailable" without the metal API key. Say it needs a key, not a bug.
- ERP Images tab shows a stray "Choose File / No file chosen" box under the Upload button. Cosmetic. Use the gold Upload button.
- Price filter ranges on the shop are sized for AED, so in INR shops most pieces fall into "40,000 and above". Avoid the price filter on Chennai and Bangalore.
- The demo shops record rates with the API's UTC date, so after midnight India time the ERP says "1 day ago". The shop shows no warning for that.
- The API log prints an "Assistant maintenance failed" warning at startup in sample mode. It didn't affect anything tested.
- Running the backend tests from an AI agent terminal fails 9 identity tests: the API rejects any environment variable with "CONNECTION" in its name, and agent terminals set some. From a normal terminal all 516 pass.

## 7. Do not promise

Payments, stock holds, a live gold feed, or the shop chatbot. They are not built yet.
