<!-- Role: Click-by-click usage script for the live demo: where to go, what to type, what to say. -->
# NBJewel demo: how to use it (click by click)

Start all three services first (see the terminal commands). Menu and button names below are from the code.
Do not use rings, bangles, watches or bracelets. They are hidden by design.

Logins
- ERP: `http://localhost:4200`, email `sample.staff@nbjewel.invalid`, password printed in the API terminal.
- Shop: `http://localhost:4300/shops/nb-jewel-demo`.

## Step 1. Sign in to the ERP
- Go to `http://localhost:4200`. Sign in.
- Say: "This is the staff system. Staff only see menus they have permission for."
- Point at the left menu: Inventory, Reservations, Metal Rates, Web Portal, Try-On Jewelry.

## Step 2. Set today's gold rate
- Left menu, Metal Rates (`/rates`).
- In "Set today's rate": Metal and purity = Gold 22K. Rate per gram (AED) = 300. Effective date = today. Click Save rate.
- Say: "Staff enter the day's rate once. Every shop price follows it."
- Old rates show red. Say: "Red means the rate is stale."
- Repeat for Silver and Platinum if time allows.

## Step 3. Add a new item (optional, 2 minutes)
- Left menu, Inventory, Item Catalog. Click the new item button (`/catalog/new`).
- Fill the form with a necklace. Use any name, a category of necklace, a metal and weight. Save.
- Say: "This is the normal ERP item. The shop shows nothing until staff publish it."
- If short on time, skip and use an existing necklace such as NKL-0007.

## Step 4. Add a photo and write the shop text
- Item Catalog, open a necklace (for example NKL-0007), tab Images.
- Click Upload item image. Pick a file from `sample-data/Jewellery Images/public-domain/`.
- Wait for the preview. Say: "The system cuts out the jewellery and cleans the background."
- Description: `Handcrafted 22K gold necklace with a classic temple design.`
- Collection: `Bridal`.
- Click Save storefront details.

## Step 5. Approve and publish
- Tick the "I checked" box. Click Approve.
- Click Confirm publish.
- Say: "Staff approve every photo before customers see it. Revoke publication pulls it back at any time."

## Step 6. See it in the shop
- Open `http://localhost:4300/shops/nb-jewel-demo`. Click Shop.
- Find the necklace. Say: "Big photo, live price."
- Open it (`/p/<id>`). Show the price breakdown. Say: "Metal weight times today's rate, plus making charge."
- Say: "If a rate is older than 3 days, the shop shows a notice that prices are indicative."

## Step 7. Change the rate and watch the price move
- Back in the ERP, Metal Rates. Gold 22K = 320. Save rate.
- Reload the product page in the shop. The price goes up. Say: "The page says the rate changed from 300 to 320."

## Step 8. Customer signs up and reserves
- In the shop, click the heart or Add to bag. A dialog opens. Click Sign up tab.
- Email: `demo.customer@example.com`. Password: `Demo-Pass-2026!` (12+ characters, upper and lower case, number, symbol). Click Create account and continue.
- Click Add to bag on the necklace. Open the bag (`/bag`).
- Fill: Full name `Aisha Khan`. Mobile number `0501234567`. Store: pick any. Visit date: tomorrow.
- Click Request a visit for 1 design.
- Say: "No online payment. The customer asks for a visit. The store calls them."

## Step 9. Staff see the reservation
- Back in the ERP, left menu, Reservations (`/reservations`).
- The row shows Reference, Customer, Phone, Store, Visit date, Designs.
- Say: "Only staff with stock access can open this page. It has customer phone numbers."

## Step 10. Virtual try-on
- Shop: open the necklace, click try-on (`/try/<id>`). Allow the camera.
- Fallback if no camera: ERP, left menu, Try-On Jewelry (`/owner/jewelry`).
- Say: "Owners decide what customers can try on. The chain behind the neck is hidden."

## Step 11. Stores
- Shop, Stores (`/stores`). Say: "Customers pick the nearest store. Locations are sample data."
- The gold, silver and platinum strip may say unavailable. Say: "It needs a metal feed key. Not a bug."

## If something breaks
- Product not in shop: check Images tab says published. Reload.
- Sign-up fails: password too weak. Use the one above.
- Anything odd: restart the API, sign in again, redo from Step 4.

## Do not say or show
- Do not promise payments, stock holds, a live gold feed, or the chatbot on the shop. Not built yet.
- Do not run the full backend test suite. 8 tests fail (`SampleIdentityRuntimeTests`).
- Sample values (300, 320 AED, the customer, the store) are made up for the demo.
