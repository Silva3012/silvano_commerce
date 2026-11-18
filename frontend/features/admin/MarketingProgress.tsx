import { MarketingEmail } from "@/types/marketing";

/** "Buyers of Summer Sessions" or "All subscribers". */
export function audienceLabel(email: MarketingEmail): string {
  return email.audience === "DropBuyers" ? `Buyers of ${email.dropName ?? "a deleted drop"}` : "All subscribers";
}

/** How far an email has got: "38 sent · 2 skipped · 10 waiting". Parts that are zero are left out, except "sent". */
export function MarketingProgress({ email }: { email: MarketingEmail }) {
  const parts = [
    `${email.sent} of ${email.total} sent`,
    email.waiting > 0 && `${email.waiting} waiting`,
    email.skipped > 0 && `${email.skipped} skipped`,
    email.failed > 0 && `${email.failed} failed`,
  ].filter(Boolean);
  return (
    <span className="text-sm text-ink-muted" data-testid="marketing-progress">
      {parts.join(" · ")}
    </span>
  );
}
