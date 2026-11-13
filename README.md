# Silvano Commerce

AI-powered e-commerce platform, built by [Silvano Solutions](https://github.com/Silva3012) (Ntsika Silvano Holdings).

Silvano Commerce is being designed as a reusable commerce platform rather than a one-off website. The initial reference implementation is a South African hair-product retailer — the architecture is intentionally kept business-agnostic so it can support additional product categories and businesses in future.

> **Status:** Proof of Concept (POC). All 14 roadmap slices are complete — see [Roadmap](#roadmap-poc) below. Not production-ready — see [Future Production Considerations](docs/SRS.md#38-future-production-considerations). The actual production cloud environment is intentionally not yet live; the code/infra for it is done and proven on Staging.

---

## Vision

```
Silvano Solutions
        │
        ▼
Silvano Commerce
        │
        ├── POC
        │
        └── Hair Commerce Implementation
                │
                └── First Production Customer
```

The hair-commerce use case is the first implementation, not the whole product. The underlying platform is meant to evolve independently of any single retailer's branding or business rules.

---

## Core Principle

> **The database is the source of truth. The backend enforces business rules. AI provides interpretation, recommendations, and natural-language interaction — it does not own business data.**

AI never invents products, prices, or stock levels, and never accesses the database directly. All AI-driven actions go through explicitly defined, controlled application tools or validated query parameters. See [docs/AI_ARCHITECTURE.md](docs/AI_ARCHITECTURE.md) for how each AI feature actually enforces this.

---

## Tech Stack

| Layer | Technology |
|---|---|
| Frontend | Next.js, React, TypeScript, Tailwind CSS |
| Backend | C#, ASP.NET Core, Entity Framework Core |
| Database | PostgreSQL |
| File storage | Azure Blob Storage (Azurite emulator for local dev) |
| AI | Anthropic Claude, abstracted behind an `IAiProvider` interface |
| Auth | JWT bearer, PBKDF2 password hashing |
| Testing | xUnit + Testcontainers (backend), Playwright (frontend e2e) |
| Infra | Docker Compose (local), Azure Container Apps + Bicep (Staging/Production), GitHub Actions (CI/CD) |

## Architecture

```mermaid
flowchart LR
    Browser["Browser"] --> FE["Next.js Frontend<br/>Storefront + Admin Portal"]
    FE -->|HTTPS| API["ASP.NET Core API<br/>Products · Cart · Orders · Inventory<br/>Auth · AI · Admin"]
    API --> DB["PostgreSQL"]
    API --> Blob["Blob Storage<br/>(product images)"]
    API -.-> LLM["Anthropic Claude"]
```

Backend follows a **modular monolith**:

```
SilvanoCommerce.Api             → HTTP endpoints, auth, request/response models
SilvanoCommerce.Application     → use cases, services, DTOs, AI orchestration
SilvanoCommerce.Domain          → entities, core business rules
SilvanoCommerce.Infrastructure  → EF Core, PostgreSQL, Anthropic, Blob Storage
```

Full architecture detail (layer dependency rules, request-flow diagrams, deployment topology) is
in [docs/architecture.md](docs/architecture.md). Rationale for each major decision is in
[docs/decisions/](docs/decisions/) (ADRs).

---

## Project Structure

```
silvano-commerce/
├── frontend/                   # Next.js app
│   └── e2e/                    # Playwright end-to-end tests
├── backend/
│   ├── SilvanoCommerce.Api/
│   ├── SilvanoCommerce.Application/
│   ├── SilvanoCommerce.Domain/
│   ├── SilvanoCommerce.Infrastructure/
│   ├── SilvanoCommerce.Application.Tests/
│   └── SilvanoCommerce.IntegrationTests/
├── infra/                      # Bicep IaC + Azure bootstrap guide
├── .github/workflows/          # CI + deploy-staging + deploy-production
├── docs/
│   ├── PRD.md
│   ├── SRS.md
│   ├── architecture.md
│   ├── API.md
│   ├── TESTING.md
│   ├── AI_ARCHITECTURE.md
│   ├── decisions/              # ADRs
│   └── screenshots/
├── docker-compose.yaml
├── .env.example
└── README.md
```

---

## Getting Started

### Prerequisites

- [Docker](https://www.docker.com/) + Docker Compose (the primary way to run this project)
- [.NET SDK](https://dotnet.microsoft.com/download) 10.0 and [Node.js](https://nodejs.org/) LTS — only needed if running the backend/frontend outside Docker

### Setup (Docker — recommended)

```bash
git clone <repo-url>
cd silvano-commerce
cp .env.example .env
# Optional: set a real Ai__ApiKey in .env to exercise the AI features beyond their
# graceful-degradation fallback (search/recommendations/admin-assistant all 503 cleanly
# without one — the rest of the app is unaffected either way).

docker compose up --build
```

This brings up everything together: PostgreSQL, Azurite (local Blob Storage emulator), the API
(`http://localhost:5172`, with Swagger UI at `/swagger`), and the frontend
(`http://localhost:3000`). Migrations apply automatically on API startup, and the dev catalogue
seeds itself on first run.

**Dev admin login:** `admin@silvano.local` / `ChangeMe-Dev-123!` (from
`backend/SilvanoCommerce.Api/appsettings.Development.json` — not a real secret, dev-only).

### Running without Docker

```bash
# Postgres + Azurite still need to be running somehow (e.g. docker compose up -d postgres azurite)

cd backend
dotnet ef database update --project SilvanoCommerce.Infrastructure --startup-project SilvanoCommerce.Api
dotnet run --project SilvanoCommerce.Api

# in a second terminal
cd frontend
npm install
npm run dev
```

### Cloud deployment (Staging / Production)

See [infra/README.md](infra/README.md) for the full Azure bootstrap — real subscription, real
cost, not something to run blindly. Staging is live and proven; Production's infrastructure code
is complete but the actual environment hasn't been stood up yet (a deliberate pause, not a gap).

---

## Testing

```bash
cd backend && dotnet test            # 96 unit + 8 integration tests
cd frontend && npm run test:e2e      # Playwright, against a running backend
```

Full detail — what runs where, and what's deliberately not automated — in
[docs/TESTING.md](docs/TESTING.md).

---

## Documentation

- [Product Requirements Document (PRD)](docs/PRD.md) — including an "As Built" amendments section
- [Software Requirements Specification (SRS)](docs/SRS.md) — including an "As Built" amendments section
- [Architecture](docs/architecture.md) — layers, request flows, deployment topology
- [AI Architecture](docs/AI_ARCHITECTURE.md) — how each AI feature stays grounded in real data
- [API Reference](docs/API.md) — every endpoint, by controller
- [Testing](docs/TESTING.md)
- [Architecture Decision Records](docs/decisions/)
- [Azure deployment guide](infra/README.md)

## Screenshots

Not yet captured in this repo — see [docs/screenshots/](docs/screenshots/) for the exact shot
list and filenames expected here once added:

<!--
![Homepage](docs/screenshots/homepage.png)
![Product detail](docs/screenshots/product-detail.png)
![Cart](docs/screenshots/cart.png)
![Admin login](docs/screenshots/admin-login.png)
![Admin product edit](docs/screenshots/admin-product-edit.png)
![Admin AI assistant](docs/screenshots/admin-ai-assistant.png)
-->

---

## Roadmap (POC)

All 14 slices complete, plus two post-roadmap additions:

- [x] **1.** Category + Product
- [x] **2.** Product Variants + Inventory
- [x] **3.** Customer Product Browsing
- [x] **4.** Cart
- [x] **5.** Orders
- [x] **6.** Admin Authentication
- [x] **7.** Admin Product Management
- [x] **8.** Admin Inventory + Orders
- [x] **9.** AI Natural-Language Product Search
- [x] **10.** AI Product Recommendations
- [x] **11.** AI Admin Assistant
- [x] **12.** Testing + Error Handling
- [x] **13.** Docker + CI/CD + Deployment *(code/infra complete; Staging live, Production bootstrap deliberately paused)*
- [x] **14.** Documentation + Portfolio *(this)*

**Beyond the original roadmap:** a full storefront visual redesign, product image
upload/storage via Azure Blob Storage, and configurable storefront homepages with YouTube videos
(the first non-retail use: a DJ selling event tickets and merchandise through the same commerce engine,
see [ADR-017](docs/decisions/ADR-017-storefront-sections-and-youtube.md)).

---

## License

TBD
