# ADR-005: AI Does Not Own Business Data

**Status:** Accepted

## Context

This is the project's Core Principle, stated in both the PRD and CLAUDE.md: the database is the
source of truth, the backend enforces business rules, and AI provides interpretation,
recommendations, and natural-language interaction — it does not own business data.

## Decision

Every AI feature is architected so the model's raw output never becomes stored business data or
bypasses existing validation:

- **Natural-language search** (Slice 9): the LLM only ever produces `AiSearchCriteria` — the
  exact same shape as the existing `ProductFilter`. The actual product query runs through
  `ProductService.GetAllProductsAsync`, the identical method traditional search already used and
  already had tests for. The LLM's output never touches the database; it only ever becomes query
  parameters for code that already existed.
- **Recommendations** (Slice 10): the LLM ranks/selects among a real candidate set the
  application already fetched (`ProductService.GetCandidateProductsAsync`). Every returned ID is
  validated against that real candidate set before being trusted — a fabricated ID is filtered
  out, not surfaced.
- **Admin assistant** (Slice 11): restricted entirely to read-only tool calls (ADR-004) — there is
  no code path by which its output could write to the database.
- **Orders** (Slice 5, predates AI but the same principle): `CreateOrderRequest` carries only
  `ProductVariantId`/`Quantity` — no price field exists anywhere in the request shape, so "never
  trust frontend-supplied totals" is enforced by the type itself, not just convention. The backend
  always computes authoritative totals from the variant's current price.

## Consequences

- "AI must never invent products, prices, or inventory quantities" (PRD AI-001) is satisfied *by
  construction* in each feature, not by a runtime check that could be forgotten or bypassed.
- Verified live, repeatedly: a fabricated product ID in a recommendations response was filtered
  out before reaching the client; placed orders' `unitPrice`/`subtotal`/`totalAmount` always
  matched the variant's real stored price, never a client-supplied number.
- Testing strategy follows the same principle (SRS §26): tests check structure, validity,
  grounding, and business constraints — never exact AI wording, since the wording isn't the thing
  that must be correct.

## Alternatives Considered

- **Letting the AI generate or modify catalogue data directly** (e.g. an admin tool that lets the
  assistant create/edit products) — rejected outright. Directly contradicts the Core Principle and
  was never on the table for this POC; SRS §16 explicitly scopes the admin assistant to read-only
  tools.
