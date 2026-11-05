# ADR-013: Self-Service Store Onboarding, Owner/Staff Roles

**Status:** Accepted

## Context

With multi-tenancy in place (ADR-011) and email available (ADR-012), stores need to be created by
the people who run them, not by an operator setting `Admin__Email`/`Admin__Password` per
deployment. A store also needs more than one login: the owner, and staff who help run it but
shouldn't change the store's settings or who works there.

## Decision

**Signup creates a closed store.** `POST /api/stores` creates the store as `PendingVerification`
(its storefront and API return `404`), its `Owner`, and its settings, all in one save, then emails
a verification link. If that email can't be sent, everything is deleted again, so a store address
is never left reserved by a store nobody can open. Confirming the link opens the store and signs
the owner in.

**Two roles, two policies.** `UserRole` is `Owner` or `Staff` (the old single `Admin` became
`Owner`). `StoreAdmin` (Owner or Staff) guards the catalogue, stock, orders and the AI assistant;
`StoreOwner` guards store settings and the team.

**Staff join by invite.** The owner invites an email address; that creates a `Staff` user with no
password and emails a link to set one. Removing a staff member deletes the user row.

**Removal takes effect immediately.** JWTs are stateless, so on its own a removed staff member's
token would keep working until it expired (60 minutes). `TenantResolutionMiddleware` now also
checks, on every signed-in request, that the token's user still exists in the store, and returns
`401` if not. That's one indexed primary-key lookup per authenticated request.

**Emailed links open a page with a confirm button.** Nothing happens on the GET itself. Email
security scanners often fetch links before the person clicks them, which would otherwise use up
single-use tokens.

**Abuse limits on email-sending endpoints.** Signup and forgot-password send email to whatever
address is typed in. They're limited to 5 requests per client IP per 15 minutes (ASP.NET Core's
built-in rate limiter), reading the client IP from the `X-Forwarded-For` hop that Azure Container
Apps' ingress appends.

**The startup admin bootstrap is retired outside local dev.** Signup replaces it; the
`ADMIN_EMAIL`/`ADMIN_PASSWORD` deployment settings are gone. Local dev still seeds an owner for
the demo store so the e2e suite and manual testing have a login.

## Consequences

- Anyone can create a store. There's no approval step or platform admin yet (deliberately out of
  scope for now).
- An unverified signup holds its address only until its 24-hour link expires. An hourly background
  job (`AbandonedSignupCleanup`) then deletes the pending store, its owner, settings and links, so
  the address can be taken again. It deletes each store in its own scope with that store set as
  current, so the DbContext's store guard still applies, and it skips (and logs) any pending store
  that somehow holds catalogue or order data rather than deleting it. Abandoned addresses become
  free between 24 and 25 hours after signup.
- Forgot-password always answers `202`, and a failed reset email is only logged, so the response
  never reveals whether an address has an account.
- Resetting a password doesn't sign out sessions already open elsewhere; they expire within an hour.
- The rate limit is per API instance (in-memory). With several replicas, the effective limit
  multiplies by the replica count. That's acceptable at this scale.

## Alternatives considered

- **ASP.NET Core Identity:** a full user-management framework (lockout, 2FA, security stamps).
  More than this POC needs, and it would replace the existing, tested password hashing and token
  code rather than build on it.
- **Short-lived tokens plus refresh tokens instead of the per-request user check:** standard at
  scale, but much more moving parts (refresh rotation, revocation lists) than one lookup.
- **Verifying on GET:** simpler links, but scanners would break them.
