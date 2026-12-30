<!-- Role: Short guide to the customer website app. -->
# Customer website and try-on

The public shop. It shows only items that staff have published. It is separate from the staff ERP in `frontend/`.

```bash
npm ci
npm start      # http://localhost:4300, needs the API on port 5155
npm test
npm run build
```

Set the API address in `public/storefront-config.json`.

Try-on helpers: add `?tune=1` to a try-on address for the position sliders, or `?cpu=1` for phones where the faster mode misbehaves.

Guides: [customer website](../docs/features/05-customer-website.md), [virtual try-on](../docs/features/06-virtual-try-on.md), [customer accounts](../docs/features/07-customer-accounts-and-reservations.md).
