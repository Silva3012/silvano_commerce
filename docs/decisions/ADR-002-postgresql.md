# ADR-002: PostgreSQL as the Primary Database

**Status:** Accepted

## Context

The catalogue, variants, inventory, orders, and users are all genuinely relational data with real
foreign-key relationships (a product belongs to a category, a variant belongs to a product, an
order has line items referencing variants). The system needed one primary datastore, with
first-class, mature .NET/EF Core support.

## Decision

PostgreSQL, accessed through EF Core via `Npgsql.EntityFrameworkCore.PostgreSQL`. One
`SilvanoCommerceDbContext`, migrations checked into the repo, `Database.MigrateAsync()` run on
every API startup in every environment (not just dev).

## Consequences

- Free and open source, with no licensing cost line in cloud deployment — unlike SQL Server's
  paid tiers (though a free dev edition exists, it's not the right fit for a real Azure-hosted
  environment).
- Azure Database for PostgreSQL Flexible Server is a well-supported managed option (used for
  both Staging and Production — see ADR-009 for why they share one server).
- Real relational integrity (unique constraints on SKU and email, foreign keys with explicit
  `DeleteBehavior`) is enforced at the database level, not just in application code.
- EF Core's LINQ-to-SQL translation has real limits that surfaced in practice — the free-text
  `Length` field (e.g. `"18\""`) can't be parsed and compared in a single SQL query, so
  colour/texture/length filtering falls back to in-memory filtering after materializing active
  variants. Documented as a known scaling caveat, acceptable at this POC's catalogue size.

## Alternatives Considered

- **SQL Server** — rejected primarily for the licensing cost model in a cloud deployment; no
  functional requirement favored it over PostgreSQL.
- **SQLite** — rejected. Fine for a single-process demo, but doesn't hold up under concurrent
  admin-portal writes alongside storefront reads, and has no real managed-cloud equivalent to
  deploy against.
- **A NoSQL document store (e.g. MongoDB)** — rejected. The actual data shape (products,
  categories, variants, orders, order items) is relational by nature; forcing it into documents
  would have meant reinventing joins in application code for no benefit, and CLAUDE.md's Core
  Principle rules out introducing a different kind of datastore without a demonstrated need.
