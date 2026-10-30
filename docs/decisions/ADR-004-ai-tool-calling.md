# ADR-004: Controlled Tool Calling for the AI Admin Assistant

**Status:** Accepted

## Context

The admin assistant (Slice 11) needed to answer natural-language questions about real business
data ("Which products are low in stock?", "Give me a sales summary") without the LLM ever having
direct database access. SRS §16 states the explicit trust rule: "if that tool does not exist, it
cannot be executed."

## Decision

A fixed, explicit allowlist of read-only tools, each mapped 1:1 to an already-existing,
already-tested Application-layer method:

| Tool | Backs onto |
|---|---|
| `get_products`, `get_product` | `ProductService` |
| `get_low_stock_products`, `get_inventory` | `InventoryService` |
| `get_orders`, `get_order`, `get_sales_summary` | `OrderService` |

`AiAdminAssistantService` owns one dispatch dictionary built from these real methods. The LLM can
only ever invoke a name present in that dictionary; any other name gets a `{"error": "Tool 'X' is
not available."}` result handed back to the model — never an exception, never a fallback to
anything broader. No destructive or write tool exists at all, by construction (SRS §16's explicit
POC guidance).

## Consequences

- SRS §16's trust rule becomes a literal, auditable dictionary lookup rather than something to
  verify against a runner's internal behavior.
- A real bug was caught by the test suite, not live testing: the first version checked the
  allowlist *after* dispatch, so an unregistered tool name still ended up recorded in the
  transparency `ToolCalls` list even though nothing executed. Fixed by moving the check before
  dispatch.
- Verified live: asked to "delete all products that are out of stock," the assistant correctly
  refused (no such tool exists) and fell back to the real `get_inventory` tool to answer the
  underlying stock question instead — never attempting anything destructive.
- Every tool call is logged by name (SRS §27), giving a real audit trail of what the AI actually
  did on every request.

## Alternatives Considered

- **A general SQL-query or raw-database-access tool** — rejected outright. Directly violates the
  Core Principle ("AI must never... access PostgreSQL directly") and would give the model
  unbounded read (and risk of accidental write) access with no way to contain misuse.
- **The Anthropic SDK's beta `BetaToolRunner`** — considered, deferred to ADR-007. The allowlist
  policy described here is independent of which loop implementation executes it.
