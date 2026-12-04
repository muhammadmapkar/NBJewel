<!-- Role: Shows where each ERP action is stored in the Docker SQL demo and the queries to see it, for the three-shop demo. -->
# Three-shop demo on SQL Server in Docker

## Start it

1. Open Docker Desktop and wait until it says it is running.
2. Stop the sample API if it is running (port 5155).
3. Run:

```bash
python3 scripts/run-sql-demo.py
```

The first run downloads SQL Server (about 1.5 GB) and takes a few minutes. When it finishes, the terminal prints:

- the SQL Server login (`127.0.0.1,1434`, user `sa`, a new password each run);
- the 3 owner emails and passwords;
- the shop website addresses.

Start the ERP (`npm --prefix frontend start`) and the shop (`npm --prefix customer-tryon start`) as usual.

Each run starts from fresh sample data in a new container named `nbjewel-sql-demo`. It never touches the `nbjewel-sqlserver` container from `docker-compose.yml`. After Ctrl+C the container keeps running so you can still look inside it.

## Where the data lives

One SQL Server, one database per shop. A shop's rows can never appear in another shop.

| Database | Holds |
| --- | --- |
| `NBJewelDemo` | All logins (owners and customers), which shop each owner belongs to, customer bags and reservations, and the original NB Jewel demo shop |
| `NBJewelDemo_nb_jewel_dubai` | Dubai's items, stock, rates, stores, photos and published pieces |
| `NBJewelDemo_nb_jewel_chennai` | Chennai's |
| `NBJewelDemo_nb_jewel_bangalore` | Bangalore's |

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

Dubai's newest items. Add an item in the ERP as the Dubai owner, then run this again:

```sql
SELECT TOP 5 ItemId, ItemCode, Name, Status, GrossWeightG, MakingValue, JSON_VALUE(StorefrontJson, '$.tryOnRequiresLogin') AS NeedsSignIn
FROM NBJewelDemo_nb_jewel_dubai.dbo.Item ORDER BY ItemId DESC;
```

What is live on Chennai's website (published, with an approved photo):

```sql
SELECT i.ItemCode, i.Name, a.State, a.QualityReview, p.Published
FROM NBJewelDemo_nb_jewel_chennai.dbo.Item i
LEFT JOIN NBJewelDemo_nb_jewel_chennai.dbo.ItemImageAsset a ON a.ItemId = i.ItemId
LEFT JOIN NBJewelDemo_nb_jewel_chennai.dbo.AiPublicationProducts p ON p.ItemId = i.ItemId;
```

Bangalore's rates, newest first:

```sql
SELECT TOP 10 r.RateId, m.Name AS Metal, p.Label AS Purity, r.RatePerGram, r.Currency, r.EffectiveAt
FROM NBJewelDemo_nb_jewel_bangalore.dbo.MetalRate r
JOIN NBJewelDemo_nb_jewel_bangalore.dbo.Purity p ON p.PurityId = r.PurityId
JOIN NBJewelDemo_nb_jewel_bangalore.dbo.Metal m ON m.MetalId = p.MetalId ORDER BY r.RateId DESC;
```

Customer reservations:

```sql
SELECT u.Email, c.Json FROM NBJewelDemo.dbo.CustomerPortals c JOIN NBJewelDemo.dbo.AspNetUsers u ON u.Id = c.Id;
```

## Hosted version (Vercel)

`python3 scripts/run-sql-demo.py --public` does the same setup. It then serves the API in public demo mode on `127.0.0.1:5157` and opens a tunnel: ngrok if it is signed in, otherwise a free Cloudflare quick tunnel (`brew install cloudflared`, no account). Vercel's `nb-jewel` project forwards `/api` to that tunnel, so the hosted ERP and shops use these same Docker databases. Keep the Mac awake and the terminal open during the demo.

A Cloudflare quick tunnel gets a new address on every run. After each run, copy the `Tunnel:` address from the terminal into Vercel, project `nb-jewel`, Settings, Environment Variables, `NBJEWEL_API_UPSTREAM`, then redeploy. A signed-in ngrok with `--ngrok-url` keeps one address.

## Limits

- Sample data only. Every run replaces the container and the data.
- The SQL tables are unchanged. The only new table is `dbo.BusinessMemberships` (`docs/business-membership-schema.sql`) in `NBJewelDemo`. A database without it keeps the old rule: every staff account belongs to the demo shop.
- Item 1 in Chennai and Bangalore has no photo on purpose: its museum photo has a grey background the cutout can't remove.
