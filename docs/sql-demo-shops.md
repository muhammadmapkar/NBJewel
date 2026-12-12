<!-- Role: Shows where each ERP action is stored in the Docker SQL demo and the queries to see it, for the one-company, three-shop demo. -->
# Gold company demo (three shops) on SQL Server in Docker

## Start it

1. Open Docker Desktop and wait until it says it is running.
2. Stop the sample API if it is running (port 5155).
3. Run:

```bash
python3 scripts/run-sql-demo.py
```

The first run downloads SQL Server (about 1.5 GB) and takes a few minutes. When it finishes, the terminal prints:

- the SQL Server login (`127.0.0.1,1434`, user `sa`, a new password each run);
- the owner email and password;
- the company website address.

Start the ERP (`npm --prefix frontend start`) and the shop (`npm --prefix customer-tryon start`) as usual.

Each run starts from fresh sample data in a new container named `nbjewel-sql-demo`. It never touches the `nbjewel-sqlserver` container from `docker-compose.yml`. After Ctrl+C the container keeps running so you can still look inside it.

## Where the data lives

One SQL Server, one database per company. The gold company's three shops (Chennai, Bangalore, Dubai) are branches inside its database: `dbo.Store` lists them and `dbo.StockByStore` says which shop stocks each piece.

| Database | Holds |
| --- | --- |
| `NBJewelDemo` | All logins (owners and customers), which shop each owner belongs to, customer bags and reservations, and the original NB Jewel demo shop |
| `NBJewelDemo_nb_jewel_gold` | The gold company's items, stock per shop, rates, shops, photos and published pieces |

The flow is: **ERP screen → .NET API → SQL table → .NET API → shop website**. The website never reads SQL directly. It calls `/api/shops/<shop>/products`, and the API reads that shop's database.

## What each ERP action writes

| You do this in the ERP | It lands in (shop database) |
| --- | --- |
| Add or edit an item (Item Catalog, + Add) | `dbo.Item` (one row) |
| Add stock to a store | `dbo.StockByStore` |
| Set today's rate (Metal Rates) | `dbo.MetalRate` (a new row; the newest row prices the shop) |
| Upload a photo (Images tab) | `dbo.ItemImageAsset` (`State` = ready, `QualityReview` = pending) |
| Tick "I checked" and Approve | `dbo.ItemImageAsset.QualityReview` = approved |
| Confirm publish | `dbo.AiPublicationProducts` (`Published` = 1). The piece is now on the website. |
| Tick "Exclusive piece" and save | `dbo.Item.StorefrontJson`, field `tryOnRequiresLogin` = true |

| A customer does this on the shop | It lands in `NBJewelDemo` |
| --- | --- |
| Signs up | `dbo.AspNetUsers` (`AccountType` = customer) |
| Adds to bag or requests a visit | `dbo.CustomerPortals.Json`, under `shops.<shop>.reservations` |

Photo files are stored on disk under `backend/NbJewel.Api/App_Data/sql-demo-shops/run-<time>/`. SQL keeps their revision, checksum and review state.

## See it yourself

Open a SQL prompt inside the container. Paste the `sa` password from the terminal when asked:

```bash
docker exec -it nbjewel-sql-demo /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa
```

If `docker` says it cannot connect, add `--context desktop-linux` after `docker`. You can also connect Azure Data Studio or VS Code's SQL Server extension to `127.0.0.1,1434` with user `sa`.

Type each query, then `GO` on its own line.

Who owns which shop:

```sql
SELECT u.Email, m.BusinessId, m.Role FROM NBJewelDemo.dbo.AspNetUsers u JOIN NBJewelDemo.dbo.BusinessMemberships m ON m.UserId = u.Id;
```

Newest items. Add an item in the ERP as the owner, then run this again:

```sql
SELECT TOP 5 ItemId, ItemCode, Name, Status, GrossWeightG, MakingValue, JSON_VALUE(StorefrontJson, '$.tryOnRequiresLogin') AS NeedsSignIn
FROM NBJewelDemo_nb_jewel_gold.dbo.Item ORDER BY ItemId DESC;
```

What is live on the website (published, with an approved photo), and which shop stocks it:

```sql
SELECT i.ItemCode, i.Name, s.Name AS Shop, a.State, a.QualityReview, p.Published
FROM NBJewelDemo_nb_jewel_gold.dbo.Item i
LEFT JOIN NBJewelDemo_nb_jewel_gold.dbo.StockByStore k ON k.ItemId = i.ItemId
LEFT JOIN NBJewelDemo_nb_jewel_gold.dbo.Store s ON s.StoreId = k.StoreId
LEFT JOIN NBJewelDemo_nb_jewel_gold.dbo.ItemImageAsset a ON a.ItemId = i.ItemId
LEFT JOIN NBJewelDemo_nb_jewel_gold.dbo.AiPublicationProducts p ON p.ItemId = i.ItemId;
```

Rates, newest first:

```sql
SELECT TOP 10 r.RateId, m.Name AS Metal, p.Label AS Purity, r.RatePerGram, r.Currency, r.EffectiveAt
FROM NBJewelDemo_nb_jewel_gold.dbo.MetalRate r
JOIN NBJewelDemo_nb_jewel_gold.dbo.Purity p ON p.PurityId = r.PurityId
JOIN NBJewelDemo_nb_jewel_gold.dbo.Metal m ON m.MetalId = p.MetalId ORDER BY r.RateId DESC;
```

Customer reservations:

```sql
SELECT u.Email, c.Json FROM NBJewelDemo.dbo.CustomerPortals c JOIN NBJewelDemo.dbo.AspNetUsers u ON u.Id = c.Id;
```

## Hosted version (Vercel)

`python3 scripts/run-sql-demo.py --public` does the same setup. It then serves the API in public demo mode on `127.0.0.1:5157` and opens a tunnel: ngrok if it is signed in, otherwise a free Cloudflare quick tunnel (`brew install cloudflared`, no account). Vercel's `nb-jewel` project forwards `/api` to that tunnel, so the hosted ERP and website use these same Docker databases. The hosted website shows the made-up name Golden Crest Jewellers (demo) instead of Joyalukkas (demo). Keep the Mac awake and the terminal open during the demo.

A Cloudflare quick tunnel gets a new address on every run. After each run, copy the `Tunnel:` address from the terminal into Vercel, project `nb-jewel`, Settings, Environment Variables, `NBJEWEL_API_UPSTREAM`, then redeploy. A signed-in ngrok with `--ngrok-url` keeps one address.

## Limits

- Sample data only. Every run replaces the container and the data.
- The SQL tables are unchanged. The only new table is `dbo.BusinessMemberships` (`docs/business-membership-schema.sql`) in `NBJewelDemo`. A database without it keeps the old rule: every staff account belongs to the demo shop.
- The demo-upload items (Chennai 7 to 10, Bangalore 20 to 23, Dubai 33 to 36) start without a photo on purpose, for the live upload. Their photos are in `sample-data/demo-photos/<shop>/demo-upload`.
