# Demo store: Marula Lane

A sample women's fashion boutique for beta testers to browse before they build their own store:
6 categories, 13 products, 44 colour/size variants with realistic stock (including a few low and
sold-out sizes), a photo per product, and store settings (name, homepage copy, and the business
description the AI features use).

It lives in its own store at **`/s/marula-lane`**. The platform landing page's "See a demo store" link
points there (`DEMO_STORE_SLUG`, set in docker-compose and Bicep). Until a store with that address
exists, the link is hidden.

- `catalogue.json`: everything the store contains. Edit it and re-run the script to change the demo.
- `images/`: one photo per product, all CC0. Sources are in [PHOTO-CREDITS.md](PHOTO-CREDITS.md).
- `seed.mjs`: loads the catalogue through the normal admin API, so the demo follows exactly the
  rules a real retailer's admin does. Node 22+, no dependencies.

## Setting it up (once per environment)

**1. Create the store** through the normal signup. It needs an email address you can receive, since
the store only opens once that email is confirmed.

| | Staging | Local (`docker compose up`) |
|---|---|---|
| Sign up at | `https://ca-silvano-staging-frontend.nicepond-e1178618.southafricanorth.azurecontainerapps.io/signup` | http://localhost:3000/signup |
| Store address | `marula-lane` | `marula-lane` |
| Confirmation email | your inbox (sender `DoNotReply@…azurecomm.net`, check spam) | Mailpit, http://localhost:8025 |

Any store name will do: the script sets it to "Marula Lane".

**2. Load the catalogue**, signed in as that store's owner (store settings are owner-only). Run it
from the repo root:

```bash
API_URL=https://ca-silvano-staging-api.nicepond-e1178618.southafricanorth.azurecontainerapps.io \
STORE=marula-lane \
OWNER_EMAIL='<the email you signed up with>' \
OWNER_PASSWORD='<the password you signed up with>' \
node scripts/demo-store/seed.mjs
```

For local, use `API_URL=http://localhost:5172`.

On PowerShell, set the variables first (`$env:API_URL = "..."` and so on), then run
`node scripts/demo-store/seed.mjs`.

The API must already include variant sizes (the `AddVariantSize` migration). Otherwise sizes are
silently dropped. Re-running after the deploy fixes that.

## Running it again

It's safe to re-run. Categories, products and variants are matched by name or SKU and updated, not
duplicated. By default it leaves alone things that may have changed since:

- **Stock** is only set for newly created variants, so test orders don't get undone. Add
  `--reset-stock` to put every variant back to the catalogue's stock.
- **Photos** are only uploaded for products without one. Add `--replace-images` to re-upload them all.
  Do this once on any environment whose photos were uploaded before image caching was added, so they
  get the year-long `Cache-Control` header that new uploads have.

Nothing is ever deleted. A product removed from `catalogue.json` stays in the store until it's
deactivated in the admin.

## Events demo store: Amojo Africa

`events/catalogue.json` is a second demo, for an event organiser: a DJ store selling tickets (General
Admission, VIP, VIP Table, one product each with a single variant whose stock is the allocation) and
merchandise (a T-shirt in S–XL, a cap). It also sets the homepage to the "Events & media" layout with
VIP in the spotlight and the General Admission crowd photo as the hero image. Each product has a CC0 photo in `events/images/` (sources in
[events/PHOTO-CREDITS.md](events/PHOTO-CREDITS.md)). There are no videos: add them under Admin → Manage
videos (the "Watch" section stays hidden until there is one).

Sign up a store (any name and address, e.g. `dj-nomvula`), then run the same script with `CATALOGUE`
set, from the repo root:

```bash
API_URL=http://localhost:5172 STORE=dj-nomvula \
OWNER_EMAIL='<your signup email>' OWNER_PASSWORD='<your password>' \
CATALOGUE=scripts/demo-store/events/catalogue.json \
node scripts/demo-store/seed.mjs
```

Re-running is safe in the same way as for Marula Lane. Note that it also resets the homepage layout
to the one in the catalogue.
