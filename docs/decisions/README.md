# Architecture Decision Records

Real decisions made while building Silvano Commerce, with the actual context and tradeoffs —
not retrofitted justifications. ADR-001 through ADR-005 expand the five one-line stubs originally
sketched in [`docs/SRS.md`](../SRS.md#35-architecture-decision-records); ADR-006 onward are
decisions the original Day-1 spec couldn't have anticipated, made during the real build.

| ADR | Decision |
|---|---|
| [ADR-001](./ADR-001-modular-monolith.md) | Modular monolith, not microservices |
| [ADR-002](./ADR-002-postgresql.md) | PostgreSQL as the primary database |
| [ADR-003](./ADR-003-ai-provider-abstraction.md) | AI provider abstraction (`IAiProvider`) |
| [ADR-004](./ADR-004-ai-tool-calling.md) | Controlled tool calling for the AI admin assistant |
| [ADR-005](./ADR-005-ai-does-not-own-business-data.md) | AI does not own business data |
| [ADR-006](./ADR-006-azure-container-apps-bicep.md) | Azure Container Apps + Bicep for deployment |
| [ADR-007](./ADR-007-hand-written-tool-loop.md) | Hand-written AI tool-calling loop, not the SDK's beta runner |
| [ADR-008](./ADR-008-ghcr-over-acr.md) | GitHub Container Registry, not Azure Container Registry |
| [ADR-009](./ADR-009-shared-postgres-server.md) | One shared PostgreSQL server across Staging and Production |
| [ADR-010](./ADR-010-azure-blob-storage-images.md) | Azure Blob Storage for product images |
| [ADR-011](./ADR-011-multi-tenancy-shared-database.md) | Multi-tenancy: shared database, store-scoped rows |
| [ADR-012](./ADR-012-email-acs-and-mailpit.md) | Azure Communication Services for email, Mailpit locally |
| [ADR-013](./ADR-013-store-onboarding-and-roles.md) | Self-service store onboarding, Owner/Staff roles |
| [ADR-014](./ADR-014-customer-accounts.md) | Optional customer accounts, email first |
| [ADR-015](./ADR-015-trusted-client-ip.md) | Trusted client IP forwarding for rate limits, AI spend caps |
| [ADR-016](./ADR-016-store-payment-gateways.md) | Each store connects its own payment gateway (PayFast sandbox in the beta) |
| [ADR-017](./ADR-017-storefront-sections-and-youtube.md) | Configurable storefront sections and YouTube videos (first use: a DJ/event store) |
| [ADR-018](./ADR-018-marketing-email-sending.md) | Marketing emails: a paced Postgres queue, claim-once sending, one-click unsubscribe |
| [ADR-019](./ADR-019-stock-concurrency.md) | Stock concurrency: Postgres `xmin` row version on inventory, retried from a fresh read |
| [ADR-020](./ADR-020-multiple-payment-gateways.md) | Several payment gateways per store, one adapter each (PayFast and Yoco first); the store's own accounts, never platform-held money |
