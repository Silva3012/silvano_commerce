# ADR-015: Trusted Client IP Forwarding, AI Spend Caps

**Status:** Accepted

## Context

Before inviting beta testers, the endpoints that cost money per call needed limits: AI search and
recommendations (public), and the admin assistant. The email-sending endpoints already had a per-IP
limit (ADR-013).

Per-IP limits had a hidden flaw. Most storefront requests reach the API from the Next.js server
(Server Components and Server Actions), not the shopper's browser. So on staging, the API saw the
frontend container's IP for every shopper, and "5 signups per IP per 15 minutes" was really 5 for
the whole platform. A few testers signing up at once would have locked each other out.

## Decision

**The frontend forwards the shopper's IP, and the API trusts it only from the frontend.**
- On server-side calls, `lib/api-client.ts` sends `X-Client-IP`, taken from the last
  `X-Forwarded-For` entry (the one the frontend's own ingress added), plus `X-Frontend-Key`.
- `TrustedClientIpMiddleware` replaces the request's client IP with `X-Client-IP` only when the key
  matches, using a constant-time comparison. Anyone else can put any IP in that header, so without
  the key it's ignored.
- Browser-side calls (checkout) already come from the shopper, so nothing is added there.
- The key is a server-only environment variable and never reaches browser JavaScript.
- Bicep generates a new random key each deployment and gives the same value to both apps, so there
  is no GitHub secret to manage.

**AI endpoints have two limits that must both pass:**
- **Per caller:** per shopper IP for search and recommendations, and per signed-in user for the
  admin assistant.
- **Per store, for AI search:** a ceiling on the store's total, so spend stays bounded even when
  many different IPs hammer one store.

Endpoints opt in with `[AiRateLimit(...)]`. One chained global limiter enforces both checks.

**Recommendations are cached per product for an hour** (`IRecommendationCache`, keyed by store
and product). Only the AI's chosen ids are cached; products are re-loaded on every request, so price,
stock or a deactivation shows immediately. A failed AI call isn't cached. With the cache, a store
triggers at most one recommendation AI call per product per hour, so recommendations need no
per-store ceiling.

The hard backstop is the monthly spend limit in the Anthropic console, set by hand outside the code.

## Consequences

- Per-shopper limits work on staging, including the existing email limits.
- Limits and the cache live in each API replica's memory. With several replicas, the effective
  limits multiply by the replica count, and a scale-out costs a few extra AI calls. That's
  acceptable at beta scale; a shared store such as Redis would fix it if it ever matters.
- A rate-limited AI search shows "please wait a minute", not the outage message.

## Alternatives considered

- **Limit per store or account only, without IPs.** Simpler, but one abusive visitor could use up a
  whole store's AI allowance for every shopper there, and signup has no store or account to limit by.
- **Trust `X-Forwarded-For` from the frontend without a key.** The API is publicly reachable, so
  anyone could send that header and claim any IP.
- **Network-level trust (only accept forwarding from the frontend's address).** Container Apps
  doesn't give the frontend a stable, distinguishable address to the API without extra networking
  (VNet integration), which is more infrastructure than a shared key.
