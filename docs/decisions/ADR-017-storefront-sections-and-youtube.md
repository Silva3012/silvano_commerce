# ADR-017: Configurable Storefront Sections and YouTube Videos

**Status:** Accepted

## Context

A real organiser, a DJ/promoter, wants a store on Silvano Commerce. They already sell tickets on Quicket, Fixr and at
the door. On Silvano Commerce they want to sell tickets, merchandise and other products, show their YouTube mixes,
and keep their buyers' details.

The brief was to make the platform able to power different kinds of storefront, not to build an event platform:
- keep one commerce engine;
- tickets stay ordinary products;
- no separate event app;
- nothing like `if store == DJ`.

Before this, every store had the same fixed homepage: a hero, "Shop by category", then "Featured products".
`StoreSettings` already held per-store text (name, hero copy, the AI's business description). Product photos were
the only media.

We looked at integrating Quicket or Fixr and decided against it. With an integration, they own the sale, the payment
and the customer relationship. Silvano Commerce already has products, stock, cart, checkout, PayFast and order
emails, so ticketing fits natively.

## Decision

**1. Homepage sections are configuration: an ordered list of section keys per store.**
- `StoreSettings.HomepageSections` is a Postgres `text[]` of keys, plus `SpotlightProductId`.
- The keys:
  - `hero`, `categories`, `featured`: the original sections.
  - `videos`, `spotlight`, `shelves`: new.
- The frontend has a registry (`features/storefront/sections.tsx`) that maps each key to a component, and the page
  renders the store's list in order. No code anywhere checks what kind of store it is.
- `null` means the original layout (`hero, categories, featured`). Every existing store, and every new one, is
  unchanged until its owner picks something else.
- Admin offers presets as starting points: "Retail" and "Events & media" (`hero, videos, spotlight, shelves`).
  The owner can then tick, untick and reorder.
- The layout has its own endpoint, `PUT /api/store-settings/homepage` (Owner). The existing text `PUT` and the demo
  store script never reset it.
- Unknown keys are rejected by the API and skipped by the frontend, so the frontend and API can be deployed in either
  order.

**2. Tickets are products.** For example:
- a "Tickets" category;
- a "General Admission" product (or variants GA, VIP and VIP Table);
- stock is the number of tickets Silvano Commerce sells. The organiser's allocation is separate from what they sell on
  Quicket or Fixr; there is no syncing.

Cart, checkout, payment, orders and the order confirmation email are reused as they are. Buyers are the store's
existing `Customer` rows.

**3. Videos are YouTube embeds, never uploads.**
- `StoreVideo` (store-owned): title, display order, active flag, and **only the validated 11-character YouTube id**,
  never a URL or HTML.
- `YouTubeVideoUrl.TryParse` accepts `watch?v=`, `youtu.be/`, `/shorts/`, `/embed/` and `/live/` links on YouTube's
  own hosts, over http(s) only. Anything else is refused with a message: other hosts, lookalike hosts, `javascript:`,
  pasted iframe HTML, playlists, oversized input.
- The frontend builds the embed address itself from the id, and checks the id again first.

**4. The player is click-to-play and uses `youtube-nocookie.com`.**
- Until a shopper presses play, the page shows only the video's thumbnail (`i.ytimg.com`).
- After that it loads YouTube's privacy-enhanced player, with a restrictive `allow` list and
  `strict-origin-when-cross-origin`.
- So visitors who don't watch never load YouTube's player or its cookies. That keeps the homepage fast and helps with
  POPIA.

**5. Videos can be deleted for real.** Products are only ever deactivated, because orders refer to them. Nothing
refers to a video, so `DELETE /api/store-videos/{id}` removes it. Deactivate/reactivate is there to hide a video for a
while.

**6. Permissions.**
- Managing videos is a `StoreAdmin` task (Owner or Staff), like the catalogue.
- The homepage layout is `StoreOwner`, like the other store settings.
- Reading videos is public.

## Consequences

- A new kind of store mostly needs new section components (and maybe a preset), not new commerce code.
- Section keys live in two places: `HomepageSections` in the API and the frontend registry plus `section-info.ts`.
  Adding a section means touching both. Comments in each point to the other.
- Videos depend on YouTube being up. If they fail to load, the rest of the page still works: videos are fetched only
  when the section is shown, and errors give an empty list.
- **Not built (deliberately, per the brief):**
  - a scannable ticket in the email (the order confirmation is the receipt);
  - door scanning and door sales;
  - event date and venue fields (they go in the product name and description for now);
  - seating and attendee management.
- **Risk before a real ticket release:** order placement checks stock and then decrements it. Simultaneous orders for
  the last tickets may both succeed. Stock reservation and concurrency handling are already the first post-beta
  candidate. Real sales also need live payments (ADR-016, "Before live payments").

## Alternatives considered

- **A `StoreType` enum (Retail, Events, ...) that picks a layout.** It's simpler at first, but every new kind of store
  means code that branches on the type, which is exactly what the brief ruled out. A type can still be added later if
  something other than layout comes to depend on it.
- **A full page builder (free-form blocks, per-section settings).** More than this use case needs. The key list can
  grow into that if stores ask for it.
- **Storing the pasted URL or embed HTML.** Rendering anything a store owner typed into an iframe invites script
  injection and tracking. Storing only the id removes that whole class of problem.
- **Uploading video files to Blob Storage.** It brings storage and bandwidth costs that grow with every view, and needs
  transcoding and adaptive streaming. YouTube already does all of that for free.
- **Integrating Quicket or Fixr for ticketing.** It hands the sale, the payment and the customer data to the ticketing
  platform. Fixr also has no public API to build on. See the Context section.
