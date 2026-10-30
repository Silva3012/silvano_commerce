# Backend — Silvano Commerce

ASP.NET Core modular monolith. See the root [README.md](../README.md), [docs/SRS.md](../docs/SRS.md), and the root [CLAUDE.md](../CLAUDE.md) (development rules, slice roadmap, current project status) for context beyond this file.

## Layout (strict dependency direction)

```
SilvanoCommerce.Api             → controllers, DI wiring, Program.cs (depends on Application, Infrastructure)
SilvanoCommerce.Application     → use cases/services, DTOs, abstractions (depends on Domain only)
SilvanoCommerce.Domain          → entities, core business rules (no dependencies)
SilvanoCommerce.Infrastructure  → EF Core DbContext, migrations, configurations, seeding (depends on Application, Domain)
SilvanoCommerce.Application.Tests → xunit tests for Application layer (EF Core InMemory)
```

- Domain must never reference Application/Infrastructure/Api.
- Application depends on Domain and its own `Abstractions` interfaces (e.g. `IAppDbContext`) — never references Infrastructure or EF's Npgsql provider directly.
- Infrastructure implements Application's abstractions (`SilvanoCommerceDbContext : DbContext, IAppDbContext`).
- Controllers stay thin: parse request → call an Application service → map result to `ActionResult`. No business logic or DbContext usage in `SilvanoCommerce.Api`.

## Conventions observed in the codebase

- Services are registered and injected via primary constructors, e.g. `ProductService(IAppDbContext dbContext)`, `ProductsController(ProductService productService)`.
- DTOs are `record` types in the `Application` layer (e.g. `ProductDto`), returned directly from services — no AutoMapper.
- EF Core entity configuration lives in `Infrastructure/Persistence/Configurations/*Configuration.cs` (`IEntityTypeConfiguration<T>`), applied via `ApplyConfigurationsFromAssembly`.
- `IAppDbContext` in `Application/Abstractions` exposes only `DbSet<T>` and `SaveChangesAsync` — extend this interface first when a new service needs a new DbSet.
- Dev-only DB seeding happens in `Program.cs` via `DbSeeder.SeedAsync` when `app.Environment.IsDevelopment()`, guarded by an `AnyAsync()` check so it only runs once against an empty DB.

## Running things

From `backend/`:

```bash
dotnet build
dotnet run --project SilvanoCommerce.Api
dotnet test
```

Migrations (also documented in the root README):

```bash
dotnet ef migrations add <Name> --project SilvanoCommerce.Infrastructure --startup-project SilvanoCommerce.Api
dotnet ef database update --project SilvanoCommerce.Infrastructure --startup-project SilvanoCommerce.Api
```

Requires PostgreSQL running (`docker compose up -d` from repo root) and `.env` loaded (`ConnectionStrings__Default`).

## Stack notes

- Target framework: `net10.0` across all projects.
- Database: PostgreSQL via `Npgsql.EntityFrameworkCore.PostgreSQL`.
- Tests: xunit + `Microsoft.EntityFrameworkCore.InMemory` in `SilvanoCommerce.Application.Tests` (unit tests); `SilvanoCommerce.IntegrationTests` runs the same suite's style of assertions against a real `Testcontainers.PostgreSql` container via `WebApplicationFactory<Program>`.
- Auth: JWT bearer (`Jwt:*` config) with an `"Admin"` policy.
- AI: Anthropic, behind `IAiProvider` (`Application/Ai/`) — see [docs/AI_ARCHITECTURE.md](../docs/AI_ARCHITECTURE.md). Image storage: Azure Blob Storage behind `IImageStorage` (`Application/Images/`), same pattern.
