<!-- Role: Integration guide for staff and customer sign-in, permissions and several shops. -->
# 9. Sign-in, permissions and shops

**What it does:** staff and customers sign in with separate cookies. Each staff account has named permissions and a list of stores it may see. One installation can hold several shops whose data stays apart.

## Keep your own ERP login

You probably want your existing staff login. Every permission check goes through one interface:

- `IPermissionAdapter` in `backend/NbJewel.Api/Identity/IdentityData.cs` takes a user ID and returns the permissions and stores. Write your own version and register it in `backend/NbJewel.Api/Identity/IdentitySetup.cs`.
- Your login must set the signed-in user on the request. `backend/NbJewel.Api/Businesses/BusinessMemberships.cs` then finds the shop the staff member belongs to.
- Each endpoint's permissions are listed in `backend/NbJewel.Api/Identity/ErpBoundaryFilter.cs`. A new controller is refused until you add it there.

## Files

| Part | Files |
| --- | --- |
| API | `backend/NbJewel.Api/Controllers/AuthController.cs`, `backend/NbJewel.Api/Identity/` |
| Staff app | `frontend/src/app/core/auth/`, `frontend/src/app/features/auth/` |
| Shops | `backend/NbJewel.Api/Businesses/` |
| Tables | `docs/identity-schema.sql`, `docs/business-membership-schema.sql` |

## Endpoints

| Endpoint | Purpose |
| --- | --- |
| `GET /api/auth/csrf` | Get the token that every change must send as `X-CSRF-TOKEN` |
| `POST /api/auth/login`, `/logout` | Sign in and out |
| `GET /api/auth/me` | Current user and permissions |
| `POST /api/auth/register` | Customer sign-up. Never creates staff |
| `POST /api/auth/confirm-email`, `/resend-verification` | Email verification |

The website sends the header `X-NB-Session: shop` so customer sign-in never replaces a staff session.

## Permissions

`items.read`, `items.write`, `prices.read`, `stock.read`, `stock.write`, `status.read`, `status.write`, `reference.read`, `chat.read`, `knowledge.manage`, `portal.manage`, `portal.publish`

**Settings:** `NBJEWEL_IDENTITY_CONNECTION`, `AI_DATA_PROTECTION_SECRET`, `AI_PLATFORM_CONNECTION`, `TRUSTED_PROXIES`. More detail: [identity](../identity-foundation.md) and [key protection](../platform-key-protection.md).

**Not built:** password reset by email, and staff account management screens.
