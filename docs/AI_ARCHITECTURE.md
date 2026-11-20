# AI Architecture

This is the most portfolio-relevant piece of the system — not because it's the most code, but
because the actual engineering problem (letting an LLM participate in a real commerce workflow
without letting it become a source of truth for business data) is where the real decisions live.
See [ADR-003](./decisions/ADR-003-ai-provider-abstraction.md),
[ADR-004](./decisions/ADR-004-ai-tool-calling.md),
[ADR-005](./decisions/ADR-005-ai-does-not-own-business-data.md), and
[ADR-007](./decisions/ADR-007-hand-written-tool-loop.md) for the decision-record form of
everything below; this document is the narrative.

## The one rule everything else follows

> The AI interprets, ranks, and answers. It never becomes the source of truth for a product,
> price, stock level, or business fact.

Every feature below is a different concrete answer to "how do we let the model help here without
letting its output become unvalidated business data."

## The provider abstraction

`Application/Ai/IAiProvider.cs` defines two methods; `Infrastructure/Ai/AnthropicAiProvider.cs` is
the only thing in the solution that knows Anthropic exists:

```csharp
Task<string> GenerateStructuredOutputAsync(string systemPrompt, string userMessage, string jsonSchema, CancellationToken ct);
Task<string> RunToolConversationAsync(string systemPrompt, string userMessage, List<AiToolDefinition> tools, Func<string, string, CancellationToken, Task<string>> executeToolAsync, CancellationToken ct);
```

No Anthropic SDK type appears anywhere outside `Infrastructure/Ai/`. Every AI feature's own tests
use a fake `IAiProvider` — fast, deterministic, free, and genuinely testing the application
logic rather than the model's wording.

## Feature 1 — Natural-language product search

**The key move: the LLM never queries the database.** It only ever extracts structured criteria —
`AiSearchService` calls `GenerateStructuredOutputAsync` with
[`ProductSearchPrompt`](../backend/SilvanoCommerce.Application/Ai/Prompts/ProductSearchPrompt.cs)
(role/task/data-constraints/fallback-behaviour, explicitly told to return every field `null`
rather than invent an unreferenced attribute), gets back JSON matching `AiSearchCriteria`, and
maps it onto the **exact same `ProductFilter`** traditional category/colour/texture/length search
already used (`ProductService.GetAllProductsAsync(filter, ct)`). The actual product query is code
that existed and was tested before this feature did.

```mermaid
flowchart LR
    Q["Customer query:<br/>affordable straight black hair<br/>around 18 inches"] --> LLM["Claude<br/>(structured output)"]
    LLM --> Criteria["AiSearchCriteria<br/>{colour, texture, minLength,<br/>maxLength, maxPrice}"]
    Criteria --> Validate["Application validation<br/>(non-negative, min <= max)"]
    Validate --> Filter["ProductFilter<br/>(same type traditional search uses)"]
    Filter --> DB["ProductService.GetAllProductsAsync<br/>→ real PostgreSQL query"]
```

Two validation layers, deliberately separate: the provider's own JSON-schema constraints, and a
second application-level pass (`AiSearchService`) checking non-negative bounds and
`minLength <= maxLength` independently — the schema can't express every invariant the business
logic cares about.

## Feature 2 — Product recommendations

Per the SRS's own flow diagram: the application generates real candidates *first*
(`ProductService.GetCandidateProductsAsync` — every other active product); the AI only ranks or
selects among those. Every returned ID is checked against that real candidate set before
anything is returned — a fabricated ID is silently filtered out, not surfaced, and the result is
capped at 3, preserving the model's own ordering.

```mermaid
flowchart LR
    Product["Viewed product"] --> Candidates["ProductService.GetCandidateProductsAsync<br/>(real, active products)"]
    Candidates --> LLM["Claude<br/>(structured output: ranked IDs)"]
    LLM --> RawIds["Raw returned IDs"]
    RawIds --> Validate["Filter: must exist in<br/>the real candidate set"]
    Validate --> Capped["Take(3), AI's order preserved"]
```

Proven live: a nonexistent/fabricated candidate ID never reaches the client; an empty candidate
pool skips the AI call entirely (no point spending a request on nothing to recommend from).

## Feature 3 — Admin assistant (tool calling)

The one feature where the AI genuinely needs *read* access to real business data — so it gets a
fixed, auditable allowlist of tools instead of a database connection. See
[ADR-004](./decisions/ADR-004-ai-tool-calling.md) for the full reasoning; in short:
`AiAdminAssistantService` holds one dispatch dictionary (`get_products`, `get_product`,
`get_low_stock_products`, `get_inventory`, `get_orders`, `get_order`, `get_sales_summary`), each
entry a real, already-tested method on `ProductService`/`InventoryService`/`OrderService`. A tool
name not in that dictionary never executes anything — the model gets a `{"error": "..."}` result,
not an exception, not a fallback to anything broader.

```mermaid
sequenceDiagram
    participant Admin
    participant Svc as AiAdminAssistantService
    participant Provider as AnthropicAiProvider
    participant Tools as Real tool dispatch dictionary

    Admin->>Svc: "Which products are low in stock?"
    Svc->>Provider: RunToolConversationAsync(prompt, question, tools, executeToolAsync)
    Provider->>Provider: Claude requests tool_use: get_low_stock_products
    Provider->>Tools: executeToolAsync("get_low_stock_products", args)
    Tools->>Tools: allowlist check BEFORE dispatch
    Tools-->>Provider: real InventoryService result (tool_result)
    Provider->>Provider: Claude drafts final answer from the real result
    Provider-->>Svc: answer + which tools were called
    Svc-->>Admin: answer, with a "Used: get_low_stock_products" transparency line
```

Verified live: asked "delete all products that are out of stock," the assistant correctly refused
(no such tool exists) and fell back to the real `get_inventory` tool to answer the underlying
stock question anyway — never attempting anything destructive, because no destructive tool exists
to attempt.

## Feature 4 — Listing assistant (notes and a photo)

`POST /api/ai/product-draft` turns an owner's notes and/or one photo into a product draft for the
new-product form (`ProductDraftService`). It's the first feature that sends an image:
`IAiProvider` gained an image-capable structured-output overload taking an `AiImage(bytes, media
type)`, and `AnthropicAiProvider` sends it as a base64 image block ahead of the text. The photo is
resized to 1000 px in the browser before it leaves it, and isn't stored by the draft.

The prompt grounds the draft in the store's real categories (ids and names) and the colour,
texture, size and length values its variants already use, and says to describe only what is
visible or stated. The code then decides, whatever the model wrote:
- **Category:** only one of the store's active categories; a made-up id is dropped. A suggested new
  category that's nearly an existing one (case, spacing, plural, one or two letters) becomes that
  category; otherwise it's offered as "Create it".
- **Price:** kept only if that amount appears in the owner's notes, so a photo-only draft never has
  one. There's no stock field in the schema at all.
- **SKUs:** made by the code (name initials and attributes), unique within the store.
- **Claims:** any sentence with a claim a photo can't prove (`100%`, human hair, silk, leather,
  "made in", authentic…) is removed unless the notes say it. The list is short and in code
  (`UnprovableClaims`); it catches the obvious cases, not every claim.

Each change comes back as a plain warning. Nothing is saved until the owner saves through the usual
product, variant and image endpoints.

## Prompt design

Every system prompt (`Application/Ai/Prompts/*.cs`) follows the same shape, deliberately:
**Role** (what this call is, and isn't — e.g. "you only extract search criteria," "you do not
answer questions, chat, or describe products"), **Task**, **Data constraints** (the specific
things it must never invent), **Expected output**, and where relevant, explicit
**fallback behaviour** ("return every field null rather than guessing"). This isn't boilerplate —
the "never invent an unreferenced attribute"/"only use tools you were given" lines are the actual
mechanism, alongside the code-level validation, that keeps each feature's output honest.

## What's deliberately out of scope

- No vector database, no embeddings, no standalone recommendation engine — the candidate-set +
  LLM-ranking approach was sufficient for this catalogue's size, and CLAUDE.md's Core Principle
  rules out introducing one without a demonstrated need.
- No live-provider calls in any automated test (see [docs/TESTING.md](./TESTING.md)) — tests
  assert on structure, validity, grounding, and business constraints (SRS §26), never on exact
  model wording.
- A known, deliberately-tracked gap: the seeded catalogue's `Texture`/`Colour` fields aren't fully
  populated on every variant, and traditional-search's exact-match filtering means some
  reasonable-sounding AI-interpreted searches correctly return zero results — a seed-data/filter-
  semantics issue, not an AI-architecture one.
