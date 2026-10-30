# ADR-010: Azure Blob Storage for Product Images

**Status:** Accepted

## Context

The storefront redesign added image-placeholder UI everywhere a product photo belongs, but no
image field or storage mechanism existed yet — deliberately deferred since Slice 2/7 as "a
genuine unspecified infrastructure decision." When picked up, the system needed real file storage
that survives Azure Container Apps' ephemeral, scale-to-zero filesystem (anything written to local
disk there is wiped on restart).

## Decision

Azure Blob Storage (`Azure.Storage.Blobs`), one public-read container (`product-images`) per
environment, provisioned by the same `environment.bicep` that already provisions everything else
for that environment — its connection string resolved via `listKeys()` on the Storage Account
Bicep itself just created, the same pattern already used for the Log Analytics workspace. Behind
an `IImageStorage` Application-layer abstraction (`AzureBlobImageStorage` in `Infrastructure`),
following the exact same Ports-and-Adapters shape as `IAiProvider` (ADR-003).

Local dev runs **Azurite** (Microsoft's official Storage emulator) as a `docker-compose` service,
so dev, staging, and production all exercise the identical `AzureBlobImageStorage` code path — no
separate "local storage" implementation to keep in sync with the real one.

## Consequences

- One image per product (not per-variant, not a multi-image gallery) — matches how the
  placeholder UI was already built, and keeps the schema/UI change small; can grow later if a
  real need for per-variant images or galleries shows up.
- A real bug was caught live during verification, not by inspection: the Blob SDK's own resolved
  URI for an uploaded image used the Docker-internal `azurite` service hostname — resolvable
  container-to-container, but not from a browser outside the Docker network. The admin upload
  itself "succeeded," but the image could never actually load. Fixed with a
  `ImageStorageOptions.PublicBaseUrl` override that only changes the *returned* URL's host, never
  the connection the SDK itself uses to talk to Azurite — the same shape of fix as the existing
  `NEXT_PUBLIC_API_BASE_URL`/`API_BASE_URL_INTERNAL` split from Slice 13. Real Azure environments
  need no such override, since a Storage Account's blob endpoint is already a single
  publicly-resolvable hostname.
- Per-environment containers (not shared, unlike the Postgres server) — storage accounts are cheap
  enough that this isn't a meaningful cost tradeoff, and it keeps staging test uploads from ever
  mixing with production's real product images.
- No new GitHub secret was needed — the connection string is resolved and injected entirely inside
  the Bicep deployment.

## Alternatives Considered

- **Local disk / container filesystem** — rejected outright. Azure Container Apps wipe it on every
  restart or scale-from-zero; an uploaded image would silently disappear the first time the
  Container App went idle and scaled back up.
- **A third-party image CDN/service** (e.g. Cloudinary) — not considered seriously; Azure Blob
  Storage is already the natural fit given the rest of the stack is already on Azure, with no
  functional gap it would fill that Blob Storage doesn't already cover for this POC's needs.
