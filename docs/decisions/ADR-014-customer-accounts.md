# ADR-014: Optional Customer Accounts, Email First

**Status:** Accepted

## Context

Shoppers have always checked out as guests: each order creates or reuses a `Customer` row by email
(case-insensitive) in that store. The PRD lists customer accounts as a future capability, and
onboarding's final phase adds them. The constraints: guest checkout must keep working unchanged,
accounts are per store (an account in one store means nothing in another), and an account must
never expose someone else's order history.

## Decision

**An account is the existing customer row plus a password.** `Customer` gains a nullable
`PasswordHash` and `EmailVerifiedAt`. Because guest orders already hang off the customer row for
that email, they appear in the account automatically. No linking or migration step is needed.

**The password is chosen through the emailed link, never on the registration form.** Registering
asks only for a name and email, then emails a link where the password is set. So:

- Typing someone else's email can't create a working account: whoever chooses the password has
  proven they read that inbox, and only then is the order history visible.
- There's nothing to "verify later". An account with a password is, by construction, a verified one.

**Responses never reveal who shops at a store.** Registering, signing in and forgot-password all
answer the same way whether or not the address is a guest, an account holder or unknown. Registering
an address that already has an account emails that person a sign-in reminder with a reset link,
instead of an error the requester could read.

**Separate session from store staff.** Customer tokens carry role `Customer` and the store's id,
and they live in their own httpOnly cookie, path-scoped to `/s/{slug}` like the admin one. The
`Customer` policy and the staff policies never overlap. The tenant middleware's "still exists"
check looks customers up in their own table and requires a password.

**Checkout knows a signed-in shopper.** The store layout reads the customer server-side and
shares it with the page. Checkout prefills the name and fixes the email to the account's, so the
order lands in that account.

## Consequences

- Admin views show customers exactly as before. Nothing exposes password state beyond what the
  order data already did.
- Anyone can still place a guest order with any email, and it will appear in that email's account.
  That's the same trust level guest checkout always had, now visible to the real owner of the address.
- No "edit profile" or "delete account" yet. Out of scope for the POC.

## Alternatives considered

- **Password on the signup form, verify the email afterwards** (the usual pattern). It needs an
  "unverified" state, and its rules for when guest orders become visible. An attacker could also
  pre-register a victim's email with the attacker's own password and wait for the victim to click
  the verification link. Email-first removes both problems.
- **A separate `CustomerAccount` table linked to customers.** It would need its own matching and
  linking logic for past guest orders, when the existing row already is the link.
