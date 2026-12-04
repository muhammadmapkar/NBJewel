<!-- Role: Step-by-step walkthrough of the new features for the manager demo, with every link and where each ERP action lands in Docker SQL. -->
# Demo test guide (three shops on SQL Server)

Tested end to end on 2026-12-04: Docker SQL, the local API, the Cloudflare tunnel and the Vercel sites.

## Links

| What | Hosted (Vercel) | On this Mac |
| --- | --- | --- |
| ERP sign-in | https://nb-jewel.vercel.app/erp/sign-in | http://localhost:4200 |
| Dubai shop (AED) | https://nb-jewel.vercel.app/shops/nb-jewel-dubai | http://localhost:4300/shops/nb-jewel-dubai |
| Chennai shop (INR) | https://nb-jewel.vercel.app/shops/nb-jewel-chennai | http://localhost:4300/shops/nb-jewel-chennai |
| Bangalore shop (INR) | https://nb-jewel.vercel.app/shops/nb-jewel-bangalore | http://localhost:4300/shops/nb-jewel-bangalore |

Owner logins: `owner.dubai@nbjewel.invalid`, `owner.chennai@nbjewel.invalid`, `owner.bangalore@nbjewel.invalid`. The passwords are printed in the terminal that ran `scripts/run-sql-demo.py` and change on every run.

The hosted sites only work while the Mac is awake, Docker is running and `run-sql-demo.py --public` is still running. Vercel forwards `/api` through a tunnel to the API on the Mac, and the API reads Docker SQL.

## Before the demo (10 minutes)

1. Docker Desktop is running.
2. If the demo script is not running, start it: `python3 scripts/run-sql-demo.py --public`. Copy the passwords and the `Tunnel:` address from the terminal.
3. If the `Tunnel:` address changed, put it in Vercel: project `nb-jewel`, Settings, Environment Variables, `NBJEWEL_API_UPSTREAM`. Then redeploy the latest production deployment (Vercel asks for your passkey).
4. Open the Dubai shop link. If it shows pieces, everything is connected.

## The flow to show

The story: **ERP screen, then .NET API, then that shop's SQL database, then .NET API, then the shop website.** The website never reads SQL itself.

### 1. Each owner has their own shop

1. Open the ERP sign-in and log in as the Dubai owner.
2. The top bar says NB Jewel Dubai. Item Catalog shows only DXB pieces.
3. Say: "Each shop is a separate database. Dubai can never see Chennai's pieces."
4. SQL: logins live in `NBJewelDemo.dbo.AspNetUsers`, and the shop each owner belongs to in `NBJewelDemo.dbo.BusinessMemberships`.

### 2. Web Portal and Shop QR (new)

1. Sidebar, Web Portal: click the gold **Open my website** button. The Dubai shop opens in a new tab.
2. Sidebar, Shop QR: the QR code and link for that shop. On the hosted site a phone scan opens the real shop.

### 3. Exclusive piece: sign in to try on (new)

1. On the Dubai shop, logged out: Emerald Drop Necklace and Gold Bird Crescent Earrings say **Sign in to try on**. The other two say **Try on**.
2. Click **Try on** on Filigree Pendant Necklace: the camera opens with no account.
3. Click **Sign in to try on**: the sign-in box opens. Sign up as a customer, and the camera opens for that piece.
4. In the ERP, open Filigree Pendant Necklace, Images tab, tick **Exclusive piece**, Save storefront details.
5. SQL: `NBJewelDemo_nb_jewel_dubai.dbo.Item`, column `StorefrontJson`, field `tryOnRequiresLogin` becomes `true`.
6. Refresh the shop: that piece now says **Sign in to try on**. Untick it afterwards.
7. Chennai's flagged piece: Gold Fringe Choker. Bangalore's: Silver Floral Collar.

### 4. Rates and currency

1. Log in as the Chennai owner, Metal Rates: rates are in INR. Change Gold 22K.
2. SQL: a new row in `NBJewelDemo_nb_jewel_chennai.dbo.MetalRate`, currency INR. The newest row prices the shop.
3. Refresh the Chennai shop: the gold prices change.

### 5. Add a photo and publish

1. As the Chennai or Bangalore owner, item 1 has no photo on purpose. Images tab, Upload a photo on a white background.
2. SQL: a row in `dbo.ItemImageAsset` (`QualityReview` = pending).
3. Tick "I checked", Approve: `QualityReview` = approved.
4. Confirm publish: `dbo.AiPublicationProducts`, `Published` = 1. The piece is now on that shop's website.

### 6. Customer reservation

1. On a shop, add a piece to the bag, sign in, request a visit. You get a reference like `NBJ-XXXXXXXX`.
2. SQL: `NBJewelDemo.dbo.CustomerPortals`, column `Json`, under `shops.<shop>.reservations`.
3. ERP, Reservations shows it.

## Show the SQL rows live

On the Mac:

```bash
docker --context desktop-linux exec -it nbjewel-sql-demo /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa
```

Paste the `sa` password from the terminal, then run the queries in `docs/sql-demo-shops.md` (type `GO` after each). The most useful one during the demo:

```sql
SELECT TOP 5 ItemCode, Name, JSON_VALUE(StorefrontJson, '$.tryOnRequiresLogin') AS NeedsSignIn
FROM NBJewelDemo_nb_jewel_dubai.dbo.Item ORDER BY ItemId DESC;
```

## Rough edges

- "Live market feed unavailable" at the top of the shop: it needs a metal price API key. Not a bug.
- The price filter ranges are sized for AED, so avoid the price filter on Chennai and Bangalore.
- A new run of the script replaces all data and passwords. The Cloudflare tunnel address also changes, and Vercel then needs the new address.
- Do not promise payments, stock holds, a live gold feed or the shop chatbot.
