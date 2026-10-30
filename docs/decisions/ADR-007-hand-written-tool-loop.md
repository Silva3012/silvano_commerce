# ADR-007: Hand-Written AI Tool-Calling Loop, Not the SDK's Beta Runner

**Status:** Accepted

## Context

The admin assistant (Slice 11) needed a request → `tool_use` → `tool_result` → ... conversation
loop against Anthropic's Messages API. The official C# SDK ships a beta `BetaToolRunner` that
automates this loop.

## Decision

Write the loop by hand inside `AnthropicAiProvider.RunToolConversationAsync`, rather than adopt
`BetaToolRunner`. The implementation keeps the exact same `client.Messages.Create` call pattern
already proven working in Slices 9 and 10, bounded at a fixed number of iterations, throwing a
dedicated exception if that bound is exceeded without a final answer.

## Consequences

- `AiAdminAssistantService`'s tool allowlist (ADR-004) is a plain, auditable dictionary lookup
  that this project's own code owns end-to-end — nothing about "which tool names can execute" is
  delegated to a third-party runner's internal behavior to verify or trust.
- Reused the exact request-construction pattern already battle-tested by Slice 9's structured
  output and Slice 10's recommendation ranking — no new SDK surface area to learn or debug under
  time pressure.
- Real precedent for caution: Slice 9 had already hit one concrete case of the SDK's actual shape
  drifting from what cached documentation/training data suggested, caught only by the compiler.
  A security-sensitive, admin-only feature was not the place to take on a second, *beta*-labeled
  SDK surface's risk of the same kind of drift.
- Tradeoff accepted: more code to own and maintain than calling a built-in runner would have
  required.

## Alternatives Considered

- **`BetaToolRunner`** — the SDK's own answer to this exact problem, and a reasonable one. Not
  chosen because it was still beta at the time, and the manual loop's auditability (ADR-004) was
  judged more valuable than the runner's convenience for this specific, admin-only, read-only-tool
  feature. Worth revisiting once the runner stabilizes out of beta, if the manual loop's
  maintenance cost ever becomes a real burden.
