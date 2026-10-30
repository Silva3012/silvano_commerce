# ADR-001: Modular Monolith, Not Microservices

**Status:** Accepted

## Context

The POC needed a backend architecture from day one. The SRS's own architectural principles
(§3.1, "Keep the POC Simple") rule out introducing distributed-systems complexity without a
demonstrated need, and CLAUDE.md's Core Principle explicitly forbids introducing microservices,
generic repositories, CQRS, MediatR, event sourcing, or message brokers "unless the project
develops an actual demonstrated requirement for them."

## Decision

A single deployable backend (`SilvanoCommerce.Api`), internally layered as a modular monolith:

```
SilvanoCommerce.Api             → HTTP endpoints, auth, request/response models
SilvanoCommerce.Application     → use cases, services, DTOs, AI orchestration
SilvanoCommerce.Domain          → entities, core business rules
SilvanoCommerce.Infrastructure  → EF Core, PostgreSQL, AI provider, Blob storage implementations
```

`Infrastructure` implements abstractions defined in `Application` (see ADR-003 for the pattern
applied to the AI provider), never the other way around. No service boundaries, no network hop
between "modules" — they're project references within one process.

## Consequences

- One deployable unit, one database transaction boundary, no distributed-transaction or
  network-partition concerns to design around.
- Simpler local dev and CI (one `dotnet test`, one container to build and run) and simpler cloud
  deployment (one Container App per environment for the API, one for the frontend).
- Scaling is whole-app, not per-component — acceptable at this POC's traffic, and genuinely the
  right tradeoff until a real, measured bottleneck says otherwise.
- The layering still gives real separation of concerns (thin controllers, business logic in
  Application, entities in Domain) without paying for distributed-systems operational cost.

## Alternatives Considered

- **Microservices** — rejected. No team, traffic, or independent-scaling need justifies the
  operational overhead (service discovery, distributed tracing, network-call failure modes) for
  a five-entity catalogue and three AI features.
- **No explicit layering** (controllers talking straight to EF Core) — rejected. Would have mixed
  HTTP concerns, business rules, and persistence together, making the AI-integration work (which
  needed Application-layer services it could call into without any web-framework dependency)
  significantly messier.
