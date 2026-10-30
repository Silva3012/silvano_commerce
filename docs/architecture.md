# Architecture

See [ADR-001](./decisions/ADR-001-modular-monolith.md) for why this shape was chosen over
microservices. This document covers the system as actually built, in more depth than the
README's summary.

## Layers

```
SilvanoCommerce.Api             → HTTP endpoints, auth, request/response models
SilvanoCommerce.Application     → use cases, services, DTOs, AI orchestration, abstractions
SilvanoCommerce.Domain          → entities, core business rules (no dependencies)
SilvanoCommerce.Infrastructure  → EF Core, PostgreSQL, Anthropic, Azure Blob Storage
```

Dependency direction is strict and one-way: `Api → Application → Domain`, with `Infrastructure`
implementing interfaces `Application` defines (`IAppDbContext`, `IAiProvider`, `IImageStorage`) —
never the reverse. `Domain` has no dependencies on anything else in the solution. Controllers stay
thin: parse the request, call an Application service, map the result to an `ActionResult`. No
business logic and no direct `DbContext` usage ever appears in `SilvanoCommerce.Api`.

```mermaid
flowchart LR
    Api["SilvanoCommerce.Api<br/>(controllers, auth, DI)"] --> App["SilvanoCommerce.Application<br/>(services, DTOs, abstractions)"]
    App --> Dom["SilvanoCommerce.Domain<br/>(entities, business rules)"]
    Infra["SilvanoCommerce.Infrastructure<br/>(EF Core, Anthropic, Blob Storage)"] -.->|implements| App
    Infra --> Dom
```

## Request flow — a read path

`GET /api/products` (storefront product listing), showing the layers a request actually passes
through:

```mermaid
sequenceDiagram
    participant FE as Next.js (Server Component)
    participant API as ProductsController
    participant Svc as ProductService
    participant DB as PostgreSQL

    FE->>API: GET /api/products?category=Bundles
    API->>Svc: GetAllProductsAsync(filter)
    Svc->>DB: SELECT via EF Core (category-translatable filters)
    DB-->>Svc: matching products + availability
    Svc-->>API: List<ProductDto>
    API-->>FE: 200 OK, JSON
```

## Request flow — a write path with AI-adjacent validation

`POST /api/orders` (order placement), showing where authoritative validation actually happens —
the frontend never supplies a price, and the backend is the only source of truth for stock and
totals:

```mermaid
sequenceDiagram
    participant FE as Next.js (client component)
    participant API as OrdersController
    participant Svc as OrderService
    participant DB as PostgreSQL

    FE->>API: POST /api/orders {customerEmail, items: [{variantId, quantity}]}
    API->>Svc: CreateOrderAsync(request)
    Svc->>DB: load each variant, check IsActive + stock
    alt insufficient stock or inactive variant
        Svc-->>API: ValidationException (names the failing variant)
        API-->>FE: 400 Bad Request
    else valid
        Svc->>DB: find-or-create Customer by email, snapshot UnitPrice,<br/>decrement Inventory, insert Order + OrderItems
        DB-->>Svc: saved (one SaveChangesAsync - atomic)
        Svc-->>API: OrderDto (backend-computed totals)
        API-->>FE: 201 Created
    end
```

The three AI features follow the same "never trust unvalidated model output" shape — see
[docs/AI_ARCHITECTURE.md](./AI_ARCHITECTURE.md) for how each one is wired.

## Deployment topology

**Local dev** (`docker compose up --build`, see [ADR-006](./decisions/ADR-006-azure-container-apps-bicep.md)
for why the cloud side looks different):

```mermaid
flowchart TB
    subgraph "Docker Compose"
        FE["frontend<br/>(Next.js, standalone)"]
        API["api<br/>(ASP.NET Core)"]
        PG["postgres"]
        AZ["azurite<br/>(Blob Storage emulator)"]
        FE --> API
        API --> PG
        API --> AZ
    end
    Browser["Your browser<br/>localhost:3000"] --> FE
    API -.->|AI calls| Anthropic["Anthropic API"]
```

**Staging / Production** (Azure, provisioned by `infra/environment.bicep` — one deployment per
environment, triggered by `.github/workflows/deploy-staging.yml` / `deploy-production.yml`):

```mermaid
flowchart TB
    subgraph "Azure Container Apps Environment (per environment)"
        FE["Frontend Container App<br/>minReplicas: 0"]
        API["API Container App<br/>minReplicas: 0"]
    end
    FE --> API
    API --> PG["Shared Postgres Flexible Server<br/>(separate DB per environment - ADR-009)"]
    API --> Blob["Storage Account<br/>(per-environment, product images - ADR-010)"]
    API -.->|AI calls| Anthropic["Anthropic API"]
    GHCR["GitHub Container Registry"] -.->|image pull| FE
    GHCR -.->|image pull| API
    GHA["GitHub Actions<br/>(build, push, Bicep deploy)"] -.->|OIDC - no stored secret| Azure["Azure"]
    GHA --> GHCR
```

## Admin vs. customer paths

The same API serves both; the only difference is the `"Admin"` authorization policy on mutation
endpoints (`[Authorize(Policy = "Admin")]`). All `GET` endpoints on `/api/products` and
`/api/categories` stay public — read access is the storefront's own browsing experience, not an
admin concern.

```mermaid
flowchart LR
    Customer["Customer"] --> Storefront["/, /products, /products/[id],<br/>/cart, /search"]
    Admin["Administrator"] --> Login["/admin/login"]
    Login -->|JWT, httpOnly cookie| Portal["/admin/*<br/>(products, categories,<br/>inventory, orders, AI assistant)"]
    Storefront --> PublicApi["Public API<br/>(GET endpoints, POST /api/orders)"]
    Portal --> AdminApi["Admin API<br/>(POST/PUT/DELETE, Admin policy required)"]
```

See [docs/decisions/](./decisions/) for the reasoning behind each major choice, and
[docs/API.md](./API.md) for the full endpoint list.
