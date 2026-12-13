<!-- Role: Step-by-step walkthrough for the manager demo of one gold company with three shops, with every link and where each ERP action lands in Docker SQL. -->
# Demo test guide (one gold company, three shops, on SQL Server)

The demo company is **Joyalukkas (demo)**, one gold company with three shops: Chennai, Bangalore and Dubai. The ERP is NB Jewel. Joyalukkas is a real company, so the name always carries "(demo)", there is no Joyalukkas logo, and the public Vercel run shows the made-up name **Golden Crest Jewellers (demo)** instead. Use the Joyalukkas name on localhost only.

## Links

| What | Hosted (Vercel) | On this Mac |
| --- | --- | --- |
| ERP sign-in | https://nb-jewel.vercel.app/erp/sign-in | http://localhost:4200 |
| Company website | https://nb-jewel.vercel.app/shops/nb-jewel-gold | http://localhost:4300/shops/nb-jewel-gold |

Owner login: `owner.gold@nbjewel.invalid`. The password is printed in the terminal that ran the script and changes on every run.

The hosted site only works while the Mac is awake, Docker is running and `run-sql-demo.py --public` is still running. Vercel forwards `/api` through a tunnel to the API on the Mac, and the API reads Docker SQL.

## Before the demo (10 minutes)

1. Docker Desktop is running.
2. If the demo script is not running, start it: `python3 scripts/run-sql-demo.py --public`. Copy the password and the `Tunnel:` address from the terminal.
3. If the `Tunnel:` address changed, put it in Vercel: project `nb-jewel`, Settings, Environment Variables, `NBJEWEL_API_UPSTREAM`. Then redeploy the latest production deployment (Vercel asks for your passkey).
4. Open the company website. If it shows pieces in emerald and gold, everything is connected.
5. Optional, live market quotes in the rates ticker: start the script as `METAL_RATES_API_KEY=<your GoldAPI.io key> python3 scripts/run-sql-demo.py --public`. Without a key the ticker shows only the shop's own rates.
6. Keep `sample-data/demo-photos/` open in Finder. `shop-1-chennai/demo-upload` and the other two hold the photos for the live upload.

## The flow to show

The story: **ERP screen, then .NET API, then the company's SQL database, then .NET API, then the website.** The website never reads SQL itself.

### 1. One company, three shops

1. Open the ERP sign-in and log in as the owner.
2. The top bar says Joyalukkas (demo). Item Catalog shows all three shops' pieces: `MAA-` codes are Chennai, `BLR-` Bangalore, `DXB-` Dubai.
3. Open the website, Stores Map: Chennai T. Nagar, Bangalore Commercial Street and Dubai Gold Souk, 6 pieces each. Browse this store shows only that shop's pieces.
4. Say: "One owner, one company, three shops. Each piece is stocked in the shop that has it."
5. SQL: the owner's login is in `NBJewelDemo.dbo.AspNetUsers`, the company in `NBJewelDemo.dbo.BusinessMemberships`, and the stock per shop in `NBJewelDemo_nb_jewel_gold.dbo.StockByStore` (StoreId 1 Chennai, 2 Bangalore, 3 Dubai).

### 2. Web Portal, Shop QR and colours

1. Sidebar, Web Portal: the colour preset is **Emerald**. Click the gold **Open my website** button. The company website opens in a new tab.
2. Sidebar, Shop QR: the QR code and link for the website. On the hosted site a phone scan opens it.

### 3. Exclusive piece: sign in to try on

1. Logged out, three pieces say **Sign in to try on**: Tiger Claw Necklace (Chennai), Jewelled Collar Necklace (Bangalore) and Silver Band Necklace (Dubai). The rest say **Try on**.
2. Click **Try on** on Heritage Gold Necklace: the camera opens with no account.
3. Click **Sign in to try on**: the sign-in box opens. Sign up as a customer, and the camera opens for that piece.
4. In the ERP, open Ruby Pendant Necklace, Images tab, tick **Exclusive piece**, Save storefront details.
5. SQL: `NBJewelDemo_nb_jewel_gold.dbo.Item`, column `StorefrontJson`, field `tryOnRequiresLogin` becomes `true`.
6. Refresh the website: that piece now says **Sign in to try on**. Untick it afterwards.

### 4. Rates

1. ERP, Metal Rates: rates are in INR for the whole company. Change Gold 22K.
2. SQL: a new row in `NBJewelDemo_nb_jewel_gold.dbo.MetalRate`, currency INR. The newest row prices the website.
3. Refresh the website: the gold prices change.

### 5. Add a photo to one shop and publish

1. Pick a shop, for example Chennai. In Finder open `sample-data/demo-photos/shop-1-chennai/demo-upload`. Each file name starts with its ERP item number, for example `07-seven-strand-satlari-...jpg` is item 7.
2. ERP, Item Catalog, open item 7 (Seven Strand Satlari, `MAA-NKL-107`). It is stocked only in Chennai. Images tab, upload that photo.
3. SQL: a row in `dbo.ItemImageAsset` (`QualityReview` = pending).
4. Tick "I checked", Approve: `QualityReview` = approved.
5. Confirm publish: `dbo.AiPublicationProducts`, `Published` = 1. The piece is now on the website. Stores, Chennai T. Nagar now says 7 published designs in stock, and Browse this store lists it with Chennai's other pieces.
6. Same for Bangalore (items 20 to 23, `shop-2-bangalore/demo-upload`) and Dubai (items 33 to 36, `shop-3-dubai/demo-upload`).
7. Bangles, nose rings and forehead pieces (`not-on-website-yet`) are ERP items only. The website shows only necklaces and earrings for now.

### 6. Customer reservation

1. On a shop, add a piece to the bag, sign in, request a visit. You get a reference like `NBJ-XXXXXXXX`.
2. SQL: `NBJewelDemo.dbo.CustomerPortals`, column `Json`, under `shops.nb-jewel-gold.reservations`.
3. ERP, Reservations shows it.

## Show the SQL rows live

On the Mac:

```bash
docker --context desktop-linux exec -it nbjewel-sql-demo /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa
```

Paste the `sa` password from the terminal, then run the queries in `docs/sql-demo-shops.md` (type `GO` after each). The most useful one during the demo:

```sql
SELECT TOP 5 ItemCode, Name, JSON_VALUE(StorefrontJson, '$.tryOnRequiresLogin') AS NeedsSignIn
FROM NBJewelDemo_nb_jewel_gold.dbo.Item ORDER BY ItemId DESC;
```

## Rough edges

- "Live market feed unavailable" at the top of the shop: it needs a metal price API key. Not a bug.
- The price filter ranges are sized for AED, so avoid the price filter on the INR website.
- The ERP top bar shows Joyalukkas (demo) on the hosted run too. Only staff see it; the public website shows Golden Crest Jewellers (demo).
- A new run of the script replaces all data and passwords. The Cloudflare tunnel address also changes, and Vercel then needs the new address.
- Do not promise payments, stock holds, a live gold feed or the shop chatbot.
