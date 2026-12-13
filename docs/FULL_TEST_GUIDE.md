# NB Jewel: full testing guide

This guide tests everything NB Jewel does as of 2026-12-13, from staff sign-in to the customer's camera try-on. Work through it in order and tick each box. Write anything that fails in the results table at the end.

Shorter guides: `docs/DEMO_TEST_GUIDE.md` (the 10-minute manager demo) and `docs/QA_TEST.md` (older detailed checks).

## What NB Jewel is

NB Jewel has three parts that talk to each other:

| Part | Who uses it | Address on the Mac | What it does |
|---|---|---|---|
| **ERP** | Shop staff and owners | http://localhost:4200 | Items, stock, prices, metal rates, photos, reservations, the company website settings |
| **Website** | Customers | http://localhost:4300/shops/nb-jewel-gold | Browse jewellery, see prices, try pieces on with the camera, wishlist, bag, book a store visit |
| **Backend (API)** | Both, behind the scenes | http://localhost:5155 (no page of its own: opening it shows 404, which is normal; http://localhost:5155/health/live should say `alive`) | Stores all data, works out prices, checks who may see what, decides what goes on the website |

The rule to remember: **nothing reaches the website until staff publish it in the ERP.** The website never reads the database itself; it always goes through the API.

### The demo data

- **One gold company:** "Joyalukkas (demo)", prices in INR, emerald and gold website. On the public Vercel site it shows as "Golden Crest Jewellers (demo)".
- **Three shops:** Chennai T. Nagar, Bangalore Commercial Street, Dubai Gold Souk.
- **39 items:** codes starting `MAA-` are Chennai, `BLR-` Bangalore, `DXB-` Dubai. Each piece is stocked only in its own shop.
- **18 pieces are on the website at the start** (6 per shop). Only necklaces and earrings can go on the website; bangles, nose rings and forehead pieces stay in the ERP.
- **Photos** are in `sample-data/demo-photos/`, one folder per shop:
  - `on-website`: already published.
  - `demo-upload`: for live uploads. The number at the start of each file name is its ERP item number.
  - `not-on-website-yet`: bangles, nose rings, forehead pieces.
- **Three "exclusive" pieces** need a customer sign-in before try-on: Tiger Claw Necklace (Chennai), Jewelled Collar Necklace (Bangalore), Silver Band Necklace (Dubai).

## 1. Start everything

Pick one way. Way A is enough for almost every test in this guide.

### Way A: on the Mac only (quick, nothing is saved)

Run each command in its own Terminal tab, from the NBJewel folder:

```bash
python3 scripts/run-sample-api.py --demo-shops --with-services
```
```bash
npm --prefix frontend start
```
```bash
npm --prefix customer-tryon start
```

- The first tab prints the sign-in details. Passwords change every run.
  - **Staff of the old demo shop:** `sample.staff@nbjewel.invalid`.
  - **Gold company owner:** `owner.gold@nbjewel.invalid`. Use this one for most tests.
- Wait until the first tab says `Setup: ready`.
- `--with-services` reads the Gemini and GoldAPI keys from `.env`. Without it, the AI suggestions, the ERP assistant and live market prices are switched off, and everything else still works.
- Everything resets when you stop the first tab.

### Way B: SQL database and the public Vercel site (what the manager sees)

1. Open Docker Desktop and wait until it says it is running.
2. Run:
   ```bash
   METAL_RATES_API_KEY=$(grep '^METAL_RATES_API_KEY=' .env | cut -d= -f2-) python3 scripts/run-sql-demo.py --public
   ```
3. Copy the owner password and the `Tunnel:` address it prints.
4. In Vercel, open project **nb-jewel**, then **Settings → Environment Variables**. Set `NBJEWEL_API_UPSTREAM` to the tunnel address, then redeploy the latest deployment.
5. ERP: https://nb-jewel.vercel.app/erp/sign-in. Website: https://nb-jewel.vercel.app/shops/nb-jewel-gold.

Keep the Mac awake and the Terminal tab open. If either stops, the hosted site stops too, and the tunnel address changes when you start it again.

### Before you test

- [ ] Use **two browser windows**: a normal one for the ERP and a private (incognito) one for the website. That way the staff login and the customer login don't mix.
- [ ] Keep `sample-data/demo-photos/` open in Finder.

## 2. ERP: staff side

Sign in at http://localhost:4200 as `owner.gold@nbjewel.invalid` unless a step says otherwise.

### 2.1 Signing in

- [ ] A wrong password shows an error and does not sign in.
- [ ] The right password opens the ERP. The top bar says **Business: Joyalukkas (demo)** and the sidebar logo says NB Jewel.
- [ ] Opening an ERP page while signed out, for example http://localhost:4200/catalog, sends you to the sign-in page.
- [ ] After five wrong passwords in a row the account is locked for a while. Do this last, or restart Way A afterwards.

### 2.2 Dashboard and menu

- [ ] **Home** shows the dashboard with Inventory and Sale widgets. These are sample figures.
- [ ] The sidebar shows Gold Scheme, Inventory → Item Catalog, Reservations, Metal Rates, Web Portal and Shop QR. Click the NB Jewel logo to collapse the sidebar, and click it again to open it.
- [ ] **Gold Scheme → Scheme Master** and **Chit Master** open. These are screen layouts only; they don't save data yet.
- [ ] **Change Password** and **Change Financial Year** open.

### 2.3 Item Catalog

Sidebar: **Inventory → Item Catalog**.

- [ ] The list shows all 39 items with `MAA-`, `BLR-` and `DXB-` codes. Next and Previous move between pages.
- [ ] The filters narrow the list, for example by category or metal.
- [ ] Open any item. The detail page shows code, name, category, metal, purity, weights, HUID and status.
- [ ] **Price breakdown**: metal value (net weight × rate per gram), making charge, stones, VAT and total. Check one total with a calculator.
- [ ] **Stock**: the item has stock only in its own shop. Use **Add stock**, and the On hand number goes up.
- [ ] **Change status**: move an item to another status and back. Only items with status Complete can go on the website.
- [ ] **Print tag** on the item page shows NB JEWEL, the item and the "Price at print time".
- [ ] **Create an item**: Item Catalog → **＋ Add**. Fill in category, design code, metal, purity, weights and making type, then save. It appears in the list.
- [ ] **Edit an item**: change its name, save, and the new name shows.

### 2.4 Metal Rates

Sidebar: **Metal Rates**.

- [ ] The table shows Gold 24K, 22K and 18K, Silver 925 and Platinum 950 in **INR**, with date and age.
- [ ] **Set today's rate** for Gold 22K to a new value. A new row appears.
- [ ] Open a 22K gold item again: its metal value and total changed to use the new rate.

### 2.5 Photos and publishing (Images tab)

Use item 7, Seven Strand Satlari (`MAA-NKL-107`), stocked only in Chennai. Its photo is `sample-data/demo-photos/shop-1-chennai/demo-upload/07-…jpg`.

- [ ] Open item 7, **Images** tab, **Upload item image**, and choose the photo.
- [ ] After a few seconds a **cutout** appears: the jewellery with the background removed. If it fails at once, the Python image tools are missing; see section 9.
- [ ] With Gemini on (`--with-services`), the description and collection are filled in by AI. **Re-generate with AI** makes a new suggestion. Nothing is saved until you click a save button.
- [ ] Edit the description, then **Save storefront details**.
- [ ] **Approve preview quality**.
- [ ] **Confirm publish**. The item is now on the website. Check it in section 3.3.
- [ ] **Exclusive piece**: tick it and save. On the website this piece now says "Sign in to try on". Untick it afterwards.
- [ ] **Camera cutout / Full cutout and cut line** (necklaces): move the cut line, then **Save camera trim**. The camera try-on uses the trimmed picture.
- [ ] **Revoke publication**: the piece disappears from the website after a refresh. Publish it again for the later tests.
- [ ] Publishing is refused when something is missing, for example an item that is not Complete or a photo that is not approved.

### 2.6 Web Portal (the company website settings)

Sidebar: **Web Portal**.

- [ ] The settings load: business name, headline, introduction, story, phone, WhatsApp, email, opening hours, logo, banner, colour preset, visible shops, featured designs (up to 12), and switches for website sections and actions.
- [ ] **Colour preset** shows Gold, Silver, Rose and Emerald, with Emerald selected.
- [ ] Change the headline, **Save draft**, then **Preview saved draft**. Check both **Desktop preview** and **Mobile preview**. The live website has not changed yet.
- [ ] **Publish**. The live website now shows the new headline.
- [ ] Try choosing a 13th featured design: it says "Choose up to 12 featured designs."
- [ ] Turn on enquiries with a WhatsApp number that doesn't start with `+`: it asks for the international format.
- [ ] **Take offline**: after a refresh the website no longer shows the shop (it says the collection could not load). Publish again to bring it back.
- [ ] Conflict check: open Web Portal in two tabs, save in one, then save in the other. The second tab offers **Keep my edit** or **Reload latest** instead of silently overwriting.

### 2.7 Shop QR

- [ ] **Shop QR** shows a QR code and the website link. **Download QR** saves the image.
- [ ] On the Vercel site (Way B), scanning the QR with a phone opens the company website.

### 2.8 Reservations

- [ ] **Reservations** lists customer visit requests with reference, customer, phone, design, store, visit date and status. Make one first in section 3.8.
- [ ] The store filter narrows the list.

### 2.9 ERP assistant (needs the Gemini key)

- [ ] Open the **Assistant** panel and ask "Which necklaces are in the Chennai shop?" The answer uses this company's own items.
- [ ] Ask about another company's data: it refuses or says it doesn't know.
- [ ] **Clear chat** empties the conversation.

### 2.10 Old demo shop features

Sign in as `sample.staff@nbjewel.invalid` (Way A). This is the original NB Jewel demo shop.

- [ ] **Try-On Jewelry** appears in the sidebar (only for this shop). Upload a jewellery picture, **Remove background**, then choose **Use background removed** or **Keep original**. The customer link opens the camera try-on.
- [ ] The gold company owner does **not** see Try-On Jewelry in the sidebar.

## 3. Website: customer side

Use the private window: http://localhost:4300/shops/nb-jewel-gold.

### 3.1 Look and header

- [ ] The header says **JOYALUKKAS (DEMO)** in an emerald green bar, with Shop, Stores Map, wishlist, bag and Sign In.
- [ ] Under the header, the **rates line** scrolls slowly from left to right and loops without a gap: Gold 24K, 22K, 18K, Silver 925, Platinum 950 in INR.
- [ ] Hovering the mouse over the rates line pauses it.
- [ ] With the GoldAPI key, the line starts with "Gold market USD …/g" items. These are market reference prices and do not change shop prices.
- [ ] With the Mac's "Reduce motion" setting on (System Settings → Accessibility → Display), the rates line stands still.
- [ ] The hero says "fine jewellery in Chennai, Bangalore and Dubai" and the demo disclaimer.
- [ ] Another shop still uses its own colours: http://localhost:4300/shops/nb-jewel-demo is maroon and gold.

### 3.2 Browsing

- [ ] **Shop** shows 18 designs (19 if you published item 7). Tabs: All, Sets, Necklaces, Earrings.
- [ ] **Filter** by metal and price narrows the list; **Clear all** resets it.
- [ ] **Sort** changes the order.
- [ ] No bangles, nose rings or forehead pieces appear anywhere.

### 3.3 Product page

- [ ] Click a piece. The page shows the cutout photo (pinch or zoom on a phone), name, metal, purity, weights, stone details and **Price breakdown**.
- [ ] The total matches the ERP's price breakdown for the same item.
- [ ] After changing the 22K rate in section 2.4, refresh: 22K prices on the website changed too.
- [ ] Item 7 from section 2.5 is on the website with the description you saved.

### 3.4 Stores Map

- [ ] **Stores Map** shows Chennai T. Nagar, Bangalore Commercial Street and Dubai Gold Souk with 6 pieces each (Chennai 7 after the item 7 upload).
- [ ] **Browse this store** on Chennai shows only Chennai pieces (`MAA-` items).
- [ ] **Use my location** asks for permission and sorts the shops by distance.

### 3.5 Camera try-on

Allow camera access when the browser asks.

- [ ] Open a normal piece, for example Heritage Gold Necklace, and click **Try on**. The camera opens without any sign-in and the necklace sits below the chin.
- [ ] Move your head: the necklace follows.
- [ ] Earrings: open an earring piece and try it on. The earrings sit at the ears.
- [ ] **Save photo**, **Retake** and **Share** work. **Back to design** returns to the product page.
- [ ] Open Tiger Claw Necklace. The button says **Sign in to try on**, and clicking it opens the sign-in box. After signing in or signing up, the camera opens for that piece.

### 3.6 Customer account

- [ ] **Sign In → sign up** with a made-up name, email and password. You are signed in.
- [ ] **Customer Profile** shows your details. Change the phone number and **Save details**.
- [ ] **Sign out**, then sign in again with the same details.

### 3.7 Wishlist and bag

- [ ] Tap the heart on a piece. The wishlist count goes up, and **Wishlist** lists it.
- [ ] Add a piece to the **bag**. The bag shows the total including VAT.
- [ ] **Move to wishlist** and **Remove** work in the bag.
- [ ] As a signed-in customer, the bag is still there after closing and reopening the browser.

### 3.8 Store visit request (reservation)

- [ ] In the bag, **Request a store visit**: choose a store and visit date, enter full name and mobile number, then send.
- [ ] The **Reservation requested** page shows a reference, the store and the date.
- [ ] Back in the ERP, **Reservations** shows the same request (section 2.8).
- [ ] **Customer Profile** lists it under store reservations.

### 3.9 WhatsApp enquiry

- [ ] With enquiries turned on and a WhatsApp number set in the Web Portal, **Enquire on WhatsApp** on a product opens WhatsApp with a message about that piece.
- [ ] With enquiries turned off, the button is not shown.

### 3.10 Phone layout

- [ ] Open the website on a phone, or make the browser narrow (about 390 px). The menu moves to the bottom bar, the rates line still scrolls, and pages fit without sideways scrolling.

## 4. Whole-flow stories

These are the stories to show the manager. Each joins the ERP and the website.

- [ ] **A new piece reaches its shop.** Upload a `demo-upload` photo to its item, approve and publish it. It appears on the website and its shop's count goes up on the Stores Map, while the other shops stay the same.
- [ ] **A rate change reprices the website.** Set today's 22K rate in Metal Rates. Every 22K price on the website and in the rates line changes after a refresh.
- [ ] **Exclusive try-on.** Tick Exclusive piece in the ERP. The website now asks for sign-in before try-on of that piece. Untick it and it's free again.
- [ ] **A customer booking reaches the shop.** A customer requests a store visit on the website, and it shows up in the ERP Reservations list.
- [ ] **Website settings.** Change the headline or colour in Web Portal, preview the draft, publish, and the live website changes. **Take offline** hides it.
- [ ] **Revoke.** Revoke a piece in the ERP, and it disappears from the website.

## 5. Safety and separation checks

- [ ] A piece that is not published cannot be opened on the website, even by typing its address. http://localhost:4300/shops/nb-jewel-gold/p/8 (item 8, a demo-upload piece) says "This design is not available".
- [ ] Turn off prices in Web Portal and publish. The website hides all prices and the rates line disappears. Turn them back on afterwards.
- [ ] The gold owner cannot open the old demo shop's data, and `sample.staff` cannot see the gold company's items.
- [ ] Signing in as a customer on the website does not sign you in to the ERP, and the other way round.
- [ ] A customer's email and password do not work on the ERP sign-in page.

## 6. Database checks (Way B only)

The SQL Server address, user and password are printed by `run-sql-demo.py`. Queries are in `docs/sql-demo-shops.md`.

- [ ] Owner login is in `NBJewelDemo.dbo.AspNetUsers`, and the company link is in `NBJewelDemo.dbo.BusinessMemberships`.
- [ ] Items are in `NBJewelDemo_nb_jewel_gold.dbo.Item`, and stock per shop is in `StockByStore` (StoreId 1 Chennai, 2 Bangalore, 3 Dubai).
- [ ] After **Set today's rate**, a new row appears in `NBJewelDemo_nb_jewel_gold.dbo.MetalRate`.
- [ ] After ticking **Exclusive piece**, that item's `StorefrontJson` contains `"tryOnRequiresLogin":true`.
- [ ] Stop and restart the script: the SQL data from the previous run is replaced, as expected for the demo.

## 7. Vercel checks (Way B only)

- [ ] https://nb-jewel.vercel.app/shops/nb-jewel-gold shows **Golden Crest Jewellers (demo)**, not Joyalukkas.
- [ ] https://nb-jewel.vercel.app/erp/sign-in signs in with the owner password from the script.
- [ ] A change made in the hosted ERP shows on the hosted website after a refresh, and is still there after reloading.
- [ ] If the site shows `DNS_HOSTNAME_NOT_FOUND`, the tunnel address changed: update `NBJEWEL_API_UPSTREAM` and redeploy.

## 8. Automated tests

Run these before a demo. They need no browser.

```bash
cd backend && dotnet test
```
```bash
npm --prefix customer-tryon test
```
```bash
npm --prefix frontend test
```
```bash
python3 -m unittest scripts/tests/test_sql_demo.py
```

Last results (2026-12-13): backend 522 passed (7 skipped), website 120, ERP 86, SQL demo script 9.

If backend tests fail on this Mac with cutout or "SQL/connection settings" errors, run them like this:
```bash
cd backend && env -u MCP_SERVER_CONNECTION_BATCH_SIZE -u MCP_CONNECTION_NONBLOCKING PATH=/opt/homebrew/bin:$PATH dotnet test
```

## 9. If something goes wrong

| What you see | Why | Fix |
|---|---|---|
| `localhost:5155` shows "HTTP ERROR 404" | Normal: the API has no page of its own | Open the ERP (4200) or website (4300); check the API at http://localhost:5155/health/live |
| "Port 5155 (or 5157) is in use" | Another API is still running | Press Ctrl+C in the Terminal tab that started it |
| Photo upload fails at once | The Python image tools are missing | `pip3 install numpy scipy pillow` |
| Vercel shows `DNS_HOSTNAME_NOT_FOUND` | The tunnel address changed or the script stopped | Section 1, Way B, steps 2 to 4 |
| No "Gold market" prices in the rates line | No GoldAPI key, or Way A without `--with-services` | Add `METAL_RATES_API_KEY=` to `.env` and restart |
| AI suggestions or the assistant don't answer | No Gemini key, or no `--with-services` | Check `GEMINI_API_KEY` in `.env` and restart |
| Map is blank | The map tiles come from OpenStreetMap on the internet | Check the internet connection |
| Website says "The collection could not load" | The API stopped, or Web Portal was taken offline | Check the API Terminal tab; or Web Portal → Publish |

## 10. Known limits

- Way A keeps everything in memory, so a restart loses all changes. Way B saves to SQL, but each run starts fresh.
- The Gold Scheme, Finance, Purchase, Sales and General menus are screen layouts only.
- Live market prices are in USD per gram of pure metal, refreshed about twice a day. They are a reference and never change shop prices.
- The hosted site depends on the Mac being awake with the script running.
- Camera try-on fit was tuned on a few faces. Check new pieces on a real camera before showing them.

## Results

| Section | Passed | Failed (what happened) | Tested by / date |
|---|---|---|---|
| 1. Start |  |  |  |
| 2. ERP |  |  |  |
| 3. Website |  |  |  |
| 4. Whole flows |  |  |  |
| 5. Safety |  |  |  |
| 6. Database |  |  |  |
| 7. Vercel |  |  |  |
| 8. Automated tests |  |  |  |
