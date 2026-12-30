<!-- Role: Integration guide for customer sign-up, bag, wishlist and store visit requests. -->
# 7. Customer accounts, bag and store visits

**What it does:** customers sign up, save a bag and wishlist, and ask for a store visit to see their pieces. Staff see the requests in the ERP. There is no payment, and a request does not hold stock.

**Needs:** [customer website](05-customer-website.md) and [sign-in](09-sign-in-and-permissions.md).

## Files

| Part | Files |
| --- | --- |
| Website | `customer-tryon/src/app/customer/`, `customer-tryon/src/app/catalog/store.service.ts`, and the bag, wishlist, reserved and profile pages in `customer-tryon/src/app/pages/` |
| ERP screen | `frontend/src/app/features/reservations/`, `frontend/src/app/core/data/reservation.service.ts` |
| API | `backend/NbJewel.Api/Controllers/CustomerPortalController.cs`, `backend/NbJewel.Api/Controllers/ReservationsController.cs`, `backend/NbJewel.Api/Storefront/CustomerPortal.cs` |
| Table | `docs/customer-portal-schema.sql` (`CustomerPortals`, one JSON row per customer) |

The wishlist is kept in the customer's browser. The bag and requests are kept on the server.

## Endpoints

| Endpoint | Purpose | Access |
| --- | --- | --- |
| `GET`, `PUT /api/customer/profile` | Customer details | signed-in customer |
| `GET /api/customer/shops/{slug}/state` | Bag and requests | signed-in customer |
| `POST /api/customer/shops/{slug}/bag` | Add to bag | signed-in customer |
| `DELETE /api/customer/shops/{slug}/bag/{productId}` | Remove from bag | signed-in customer |
| `POST /api/customer/shops/{slug}/reservations` | Ask for a visit | signed-in customer |
| `GET /api/reservations` | Requests for staff | `items.read`, `stock.read` |

## Add it

1. Create the `CustomerPortals` table in the database that holds the login tables.
2. Copy the API files and the ERP Reservations screen.
3. To send requests into your own order or enquiry module, add that call in the `Reserve` action of `CustomerPortalController.cs`.
4. Set up email if you want new accounts verified. This is on by default outside Development.

**Settings:** `NBJEWEL_IDENTITY_CONNECTION`, `APP_PUBLIC_ORIGIN`, `SMTP_HOST`, `SMTP_PORT`, `SMTP_FROM`, `SMTP_USERNAME`, `SMTP_PASSWORD`, `AiSecurity__RequireEmailVerification`.
