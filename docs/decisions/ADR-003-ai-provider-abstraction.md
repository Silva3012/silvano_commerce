# ADR-003: AI Provider Abstraction

**Status:** Accepted

## Context

Three features (natural-language product search, recommendations, admin assistant) all need to
call an external LLM. The SRS requires the AI provider to sit behind an application-level
interface rather than being called directly from business logic, so provider-specific SDK types
never leak into `Application`.

## Decision

`IAiProvider` is defined in `Application/Ai/`, with a concrete `AnthropicAiProvider` implemented
in `Infrastructure/Ai/` — the same Ports-and-Adapters shape already used for persistence
(`IAppDbContext`/`SilvanoCommerceDbContext`). Two methods ended up being needed in practice:

- `GenerateStructuredOutputAsync(systemPrompt, userMessage, jsonSchema, ct)` — one-shot
  structured-output calls (search criteria extraction, recommendation ranking).
- `RunToolConversationAsync(systemPrompt, userMessage, tools, executeToolAsync, ct)` — the
  multi-turn tool-calling loop for the admin assistant (see ADR-004, ADR-007).

Tool schemas and JSON schemas are passed as plain strings/JSON — no Anthropic SDK type (`Tool`,
`Message`, etc.) appears anywhere in `Application`.

## Consequences

- Swapping AI providers would only ever touch `Infrastructure/Ai/AnthropicAiProvider.cs` plus its
  DI registration in `Program.cs` — zero changes needed anywhere in `Application` or `Api`.
- The abstraction's reuse value was proven live, not just theoretical: Slice 10 (AI
  Recommendations) needed **zero changes** to `IAiProvider` or `AnthropicAiProvider` — it reused
  the exact same `GenerateStructuredOutputAsync` method Slice 9's search feature had already
  built and tested.
- Unit tests for every AI feature use a fake `IAiProvider` test double — no live Anthropic API
  calls in the automated test suite (costly, non-deterministic, and unnecessary to prove the
  application-layer logic is correct).
- The interface grew by exactly one method, added only when a real feature (Slice 11) actually
  needed it — not speculatively designed up front for capabilities nothing used yet.

## Alternatives Considered

- **Calling the Anthropic SDK directly from `Application` services** — rejected. Violates
  CLAUDE.md's "AI-provider-specific code in Infrastructure" rule, couples business logic to one
  vendor's SDK types, and would make the fake-provider test-double pattern impossible without
  reaching for a heavier mocking framework.
- **A generic multi-provider abstraction layer from day one** (e.g. supporting OpenAI and
  Anthropic simultaneously) — rejected as premature. One provider was integrated because one
  provider was actually needed; the interface can grow when a second one is.
