# Demo store: Marula Lane

A sample women's fashion boutique for beta testers to browse before they build their own store:
6 categories, 13 products, 44 colour/size variants with realistic stock (including a few low and
sold-out sizes), a photo per product, and store settings (name, homepage copy, and the business
description the AI features use).

- `catalogue.json`: everything the store contains. Edit it and re-run the script to change the demo.
- `images/`: one photo per product, all CC0. Sources are in [PHOTO-CREDITS.md](PHOTO-CREDITS.md).
- `seed.mjs`: loads the catalogue through the normal admin API, so the demo follows exactly the
  rules a real retailer's admin does. Node 22+, no dependencies.

## Running it

It signs in as the store's **owner** (store settings are owner-only). Run it from the repo root:

```bash
API_URL=https://ca-silvano-staging-api.nicepond-e1178618.southafricanorth.azurecontainerapps.io \
STORE=silvano \
OWNER_EMAIL='admin@silvano.staging' \
OWNER_PASSWORD='<the store owner password>' \
node scripts/demo-store/seed.mjs
```

On PowerShell, set the variables first (`$env:API_URL = "..."` and so on), then run
`node scripts/demo-store/seed.mjs`.

The API must already include variant sizes (the `AddVariantSize` migration). Otherwise sizes are
silently dropped. Re-running after the deploy fixes that.

## Locally

Locally the demo lives in its own store, `marula-lane`, because the `silvano` store keeps the hair
catalogue the automated tests rely on. docker-compose sets `DEFAULT_STORE_SLUG: marula-lane`, so the
landing page's "See a demo store" link points at it. To create it on a fresh local database:

1. With `docker compose up` running, sign up at http://localhost:3000/signup with the store address
   `marula-lane` (any email and password).
2. Open the confirmation email in Mailpit (http://localhost:8025) and confirm.
3. Seed it:

   ```bash
   API_URL=http://localhost:5172 STORE=marula-lane OWNER_EMAIL='<the email you used>' \
   OWNER_PASSWORD='<the password you used>' node scripts/demo-store/seed.mjs
   ```

Until the store exists, the landing page simply hides the demo link.

## Running it again

It's safe to re-run. Categories, products and variants are matched by name or SKU and updated, not
duplicated. By default it leaves alone things that may have changed since:

- **Stock** is only set for newly created variants, so test orders don't get undone. Add
  `--reset-stock` to put every variant back to the catalogue's stock.
- **Photos** are only uploaded for products without one. Add `--replace-images` to re-upload them all.

Nothing is ever deleted. A product removed from `catalogue.json` stays in the store until it's
deactivated in the admin.
