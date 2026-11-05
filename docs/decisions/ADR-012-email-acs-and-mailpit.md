# ADR-012: Azure Communication Services for Email, Mailpit Locally

**Status:** Accepted

## Context

Onboarding needs transactional email: verifying a new store owner's address, staff invites, and
password resets for admins and customers. Each of those emails carries a link that acts on
someone's account, so the links have to be single-use, short-lived and safe if the database leaks.
The PRD asks for an email service as a separate capability, not tied into business logic.

## Decision

**An `IEmailSender` port in Application, with two adapters in Infrastructure**, the same
shape as `IAiProvider` (ADR-003) and `IImageStorage` (ADR-010):

- **Azure Communication Services Email** in staging and production. It's provisioned by
  `environment.bicep` alongside everything else, with an Azure-managed sending domain, so no DNS
  setup is needed. Its connection string comes from `listKeys()`, so there's no new GitHub secret.
- **SMTP to Mailpit** in local dev. Mailpit is a `docker-compose` service that catches every
  message in a web inbox at `localhost:8025`, so verification and reset links can be clicked
  locally without sending real mail.
- With `Email:Provider` unset, the app still starts, and only sending fails, with a clear error.
  This is the same posture as an unset AI key.

Every email goes through one layout (`EmailLayout`), which produces both plain-text and HTML
bodies and HTML-encodes all text, since store names are typed by whoever signs up.

**Links use one-time tokens** (`OneTimeTokenService`, `OneTimeTokens` table):

- 32 random bytes, base64url in the link. Only the SHA-256 hash is stored.
- A token is tied to one purpose and one subject, and expires.
- Redeeming marks it used. `UsedAt` is a concurrency token, so two simultaneous clicks can't both
  succeed (proven against real Postgres).
- Issuing a new token for the same purpose and subject cancels the old one, so only the latest
  email's link works.
- The table isn't store-filtered (unlike ADR-011's business data): a link is redeemed before the
  person is signed in, sometimes for a store that isn't active yet. Holding the token is the proof.

## Consequences

- Emails are sent inline, during the request. There's no queue or retry: if the provider is down,
  the action that needed the email fails and can be retried by the user. That's fine at POC
  volume; a background queue can sit behind `IEmailSender` later without changing callers.
- The Azure-managed domain has low sending limits and a generic `azurecomm.net` sender. A custom
  domain should replace it before real customer volume.
- The subscription must have the `Microsoft.Communication` resource provider registered once
  (see `infra/README.md`).

## Alternatives considered

- **SendGrid / Postmark / Resend:** good APIs, but another vendor account and API key to manage.
  ACS keeps billing, secrets and provisioning inside the Azure setup that already exists.
- **Logging links to the console in dev instead of Mailpit:** simpler, but it skips the real SMTP
  path and the HTML rendering, which are what's worth checking locally.
