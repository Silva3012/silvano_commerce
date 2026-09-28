# Silvano Commerce

AI-powered e-commerce platform, built by [Silvano Solutions](https://github.com/Silva3012) (Ntsika Silvano Holdings).

Silvano Commerce is being designed as a reusable commerce platform rather than a one-off website. The initial reference implementation is a South African hair-product retailer — the architecture is intentionally kept business-agnostic so it can support additional product categories and businesses in future.

> **Status:** Proof of Concept (POC) in active development. Not production-ready — see [Future Production Considerations](docs/SRS.md#38-future-production-considerations).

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

AI never invents products, prices, or stock levels, and never accesses the database directly. All AI-driven actions go through explicitly defined, controlled application tools.

---

## Tech Stack

| Layer | Technology |
|---|---|
| Frontend | Next.js, React, TypeScript, Tailwind CSS |
| Backend | C#, ASP.NET Core, Entity Framework Core |
| Database | PostgreSQL |
| AI | External LLM provider, abstracted behind an `IAiProvider` interface |
| Infra | Docker, GitHub Actions (CI/CD), cloud deployment |

## Architecture

```
┌───────────────────────────────────────────┐
│              Next.js Frontend              │
│                                             │
│  Customer Storefront    Admin Portal       │
└───────────────────┬───────────────────────┘
                     │
                   HTTPS
                     │
                     ▼
┌───────────────────────────────────────────┐
│            ASP.NET Core API                │
│                                             │
│ Products │ Cart │ Orders │ Inventory       │
│ Auth     │ AI   │ Admin                    │
└───────────────┬─────────────────┬─────────┘
                │                 │
                ▼                 ▼
        ┌──────────────┐   ┌───────────────┐
        │ PostgreSQL   │   │ AI Provider   │
        │ Commerce DB  │   │ LLM           │
        └──────────────┘   └───────────────┘
```

Backend follows a **modular monolith**, layered as:

```
SilvanoCommerce.Api             → HTTP endpoints, auth, request/response models
SilvanoCommerce.Application     → use cases, services, DTOs, AI orchestration
SilvanoCommerce.Domain          → entities, core business rules
SilvanoCommerce.Infrastructure  → EF Core, PostgreSQL, AI provider implementation
```

Full rationale for these decisions is in [`docs/decisions/`](docs/decisions/) (ADRs).

---

## Project Structure

```
silvano-commerce/
├── frontend/               # Next.js app
├── backend/
│   ├── SilvanoCommerce.Api/
│   ├── SilvanoCommerce.Application/
│   ├── SilvanoCommerce.Domain/
│   └── SilvanoCommerce.Infrastructure/
├── docs/
│   ├── PRD.md
│   ├── SRS.md
│   ├── architecture.md
│   └── decisions/          # ADRs
├── docker-compose.yml
├── .env.example
└── README.md
```

---

## Getting Started

### Prerequisites

- [.NET SDK](https://dotnet.microsoft.com/download) (8.0+)
- [Node.js](https://nodejs.org/) (LTS)
- [Docker](https://www.docker.com/) + Docker Compose

### Setup

1. Clone the repo and copy the environment file:
   ```bash
   git clone <repo-url>
   cd silvano-commerce
   cp .env.example .env
   ```

2. Start PostgreSQL:
   ```bash
   docker compose up -d
   ```

3. Load the environment variables from the repo root:
   ```bash
   set -a
   source .env
   set +a
   ```

4. Run database migrations:
   ```bash
   cd backend
   dotnet ef database update --project SilvanoCommerce.Infrastructure --startup-project SilvanoCommerce.Api
   ```

5. Start the backend API:
   ```bash
   dotnet run --project SilvanoCommerce.Api
   ```

6. Start the frontend:
   ```bash
   cd ../frontend
   npm install
   npm run dev
   ```

The API will be available at `https://localhost:PORT` and the frontend at `http://localhost:3000` (exact ports depend on your local config).

### Environment Variables

Use the repo-level [.env](.env) for local secrets, and keep the sample values in [.env.example](.env.example). The PostgreSQL connection string must be quoted in the shell because it contains semicolons:

```env
ConnectionStrings__Default="Host=localhost;Port=5432;Database=silvano_commerce;Username=silvano;Password=silvano_dev"
```

This matches the ASP.NET Core configuration key used in [backend/SilvanoCommerce.Api/Program.cs](backend/SilvanoCommerce.Api/Program.cs#L5-L9). Never commit `.env` — only `.env.example`.

---

## Documentation

- [Product Requirements Document (PRD)](docs/PRD.md)
- [Software Requirements Specification (SRS)](docs/SRS.md)
- [Architecture Decision Records](docs/decisions/)

---

## Roadmap (POC)

- [ ] **Phase 1** — Foundation (repo, Next.js, ASP.NET Core, PostgreSQL, Docker, migrations)
- [ ] **Phase 2** — Commerce (categories, products, variants, inventory, cart)
- [ ] **Phase 3** — Admin (auth, product management, inventory, orders)
- [ ] **Phase 4** — AI (provider abstraction, NL search, recommendations, admin assistant)
- [ ] **Phase 5** — Quality (tests, error handling, logging, docs, deployment)

---

## License

TBD
```
