<!-- Role: Entry point for the ERP team: which features are here, where each one lives and how to add it to an existing ERP. -->
# NB Jewel features for your ERP

This repository holds the features built for NB Jewel, ready for your team to add to your own ERP. Each feature has its own guide: what it does, which files to copy, its endpoints, tables and settings, and what it depends on. You can take one feature or all of them.

**Stack:** Angular 20, ASP.NET Core (.NET 10), SQL Server 2022. All data here is made up, including the shop "Golden Crest Jewellers".

**Demo website:** https://nb-jewel.vercel.app. Products and sign-in work only while the demo server is running, so run it locally to try everything.

## Features

Start with the [shared base](docs/features/00-shared-base.md). It explains the one class that connects the features to your data.

| # | Feature | What you get | Needs |
| --- | --- | --- | --- |
| 1 | [Item catalog and stock](docs/features/01-item-catalog-and-stock.md) | Item, status, variant and stock screens | Shared base |
| 2 | [Metal rates and pricing](docs/features/02-metal-rates-and-pricing.md) | Daily rates that update every price | Shared base |
| 3 | [Photo upload and background removal](docs/features/03-photo-upload-and-cutout.md) | Clean product images from normal photos | Shared base, Python |
| 4 | [Publish to the website](docs/features/04-publish-to-website.md) | Staff decide what customers can see | 3 |
| 5 | [Customer website](docs/features/05-customer-website.md) | Public shop, controlled from the ERP | 4 |
| 6 | [Virtual try-on](docs/features/06-virtual-try-on.md) | Customers try pieces on with the camera | 3, and 5 or your own site |
| 7 | [Customer accounts and store visits](docs/features/07-customer-accounts-and-reservations.md) | Sign-up, bag and visit requests | 5, 9 |
| 8 | [AI assistant](docs/features/08-ai-assistant.md) | Staff ask questions about ERP data | Shared base, SQL Server, Gemini key |
| 9 | [Sign-in and permissions](docs/features/09-sign-in-and-permissions.md) | Permission checks that can use your login | None |

If your ERP already has items, stock and rates, skip 1 and 2. A good order is shared base, 9, 3, 4, 5, 6, 7, then 8.

**Not features:** the dashboard figures, Scheme Master, Chit Master, Financial Year and Change Password screens are layouts with fixed sample values. The "Needs attention" box on the dashboard does use real data. You do not need the rest.

## How it fits together

```mermaid
flowchart LR
  ERP["Staff ERP<br/>frontend/"] --> API
  WEB["Customer website<br/>customer-tryon/"] --> API
  API["ASP.NET Core API<br/>backend/NbJewel.Api"] --> REPO["IItemRepository<br/>you connect this"]
  REPO --> DATA[("Your ERP data")]
  API --> DB[("SQL Server tables<br/>added by the features")]
  API --> PY["Python photo cutout"]
  API -.-> AI["Gemini, GoldAPI, SMTP<br/>optional"]
```

The browser never talks to SQL Server or Gemini. Keys stay on the API server.

## Folders

| Path | Contents |
| --- | --- |
| `docs/features/` | One guide per feature |
| `docs/*.sql` | Table scripts |
| `backend/NbJewel.Api/` | API |
| `backend/NbJewel.Api.Tests/` | API tests |
| `frontend/` | Staff screens |
| `customer-tryon/` | Customer website and try-on |
| `scripts/` | Photo cutout, local start, database and hosting scripts |
| `sample-data/` | Made-up items, rates and free museum photos |

## Try it locally

You need the .NET 10 SDK, Node.js 24 and Python 3. No database or keys are needed.

```bash
npm --prefix frontend ci
npm --prefix customer-tryon ci
python3 -m pip install numpy scipy pillow
```

Then run each of these in its own terminal:

```bash
python3 scripts/run-sample-api.py --demo-shops
npm --prefix frontend start
npm --prefix customer-tryon start
```

Wait for `Setup: ready`. The first terminal prints the staff email and a temporary password.

- Staff ERP: http://localhost:4200
- Customer website: http://localhost:4300
- API list (Swagger): http://localhost:5155/swagger

Data entered in this mode is lost when the API stops. The AI assistant needs SQL Server, so it is unavailable here.

## Settings

Set these on the API server as environment variables. [`.env.example`](.env.example) lists them all, and [`appsettings.Example.json`](backend/NbJewel.Api/appsettings.Example.json) shows the same settings as JSON. Never commit real values.

| Setting | Needed for |
| --- | --- |
| `Repository__Provider` | `Sample` (default) or `Sql` |
| `NBJEWEL_SQL_CONNECTION` | Items, stock and rates in SQL mode |
| `NBJEWEL_IDENTITY_CONNECTION` | Sign-in and customer accounts |
| `AI_PLATFORM_CONNECTION` | Publishing and AI tables. Uses the identity connection if not set |
| `AI_DATA_PROTECTION_SECRET` | Required outside Development. A random 32-byte value in base64 |
| `CORS_ORIGINS`, `APP_PUBLIC_ORIGIN`, `AllowedHosts` | Your website and ERP addresses |
| `TRUSTED_PROXIES` | Your proxy address, if there is one |
| `ITEM_ASSET_STORAGE_PATH`, `BUSINESS_STORAGE_PATH` | Folders for images and website settings. Back them up |
| `CUTOUT_PYTHON_PATH` | Python with numpy, scipy and Pillow |
| `GEMINI_API_KEY`, `GEMINI_MODEL` | AI assistant and photo descriptions |
| `METAL_RATES_API_KEY` | Live market reference |
| `SMTP_HOST`, `SMTP_PORT`, `SMTP_FROM`, `SMTP_USERNAME`, `SMTP_PASSWORD` | Email verification |

## Database

**In your ERP database:** review the script named in each feature guide, then run only the ones you need. Take a backup first. The API never creates or changes tables when it starts.

**For a local test database with sample data:** copy `.env.example` to `.env`, fill in `MSSQL_SA_PASSWORD` and `NBJEWEL_SQL_CONNECTION` (it must name a database), start Docker, then run:

```bash
./scripts/setup-db.sh --all-shops
```

To start the API on it, load `.env` with all three connections set, then run `python3 scripts/run-sql-api.py`. Create the first staff account with `dotnet run --project backend/NbJewel.Api -- --bootstrap-identity`, after setting `NBJEWEL_BOOTSTRAP_EMAIL`, `NBJEWEL_BOOTSTRAP_PASSWORD` and `Repository__Provider=Sql`. That command works only in Development.

Do not add `--reset` unless you want the database deleted.

## Tests

```bash
dotnet test backend/NbJewel.Api.Tests
npm --prefix frontend test
npm --prefix customer-tryon test
python3 -m unittest discover -s scripts/tests
node --test scripts/tests/hosting-build.test.mjs
```

Production builds (`npm --prefix frontend run build` and `npm --prefix customer-tryon run build`) need internet access, because Angular downloads the Google fonts.

SQL tests are skipped unless `NBJEWEL_SQL_CONNECTION` is set. Point it at a throwaway server only.

## Before going live

- Confirm the [assumed rules](docs/features/00-shared-base.md#assumed-rules-to-check) with NB Jewel.
- Complete the [data privacy checklist](docs/data-privacy-checklist.md) before the AI sees real data.
- Remove `@imgly/background-removal` from `frontend/package.json`. No code uses it, and its AGPL-3.0 licence may not suit a commercial product.
- Read the [deployment checklist](docs/platform-deployment.md) and [hosting guide](docs/combined-hosting.md).

There are no online payments, stock holds or password resets in this code.
