import { BackLink } from "@/components/layout/BackLink";
import { requireOwner } from "@/features/auth/session";
import { getPaymentSettings } from "@/features/admin/payments-api";
import { disconnectPaymentsAction, connectTestMerchantAction } from "@/features/admin/payments-actions";
import { PayFastSettingsForm } from "@/features/admin/PayFastSettingsForm";
import { storePath } from "@/lib/store-path";

export default async function PaymentsPage({ params, searchParams }: PageProps<"/s/[store]/admin/payments">) {
  const { store } = await params;
  const session = await requireOwner(store);
  const [settings, { saved, disconnected }] = await Promise.all([getPaymentSettings(session), searchParams]);

  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href={storePath(store, "/admin")} label="Admin" />
      <h1 className="font-display text-2xl font-medium mb-2">Payments</h1>
      <p className="text-sm text-ink-muted mb-4 max-w-xl">
        Shoppers pay on PayFast&apos;s own payment page, and the money goes to your PayFast account, never through
        Silvano Commerce. Without a connected account, orders are placed as test orders with nothing to pay.
      </p>
      <p className="text-sm rounded-lg bg-warning-bg text-warning-text px-3 py-2 mb-6 max-w-xl">
        During the beta, payments only run in PayFast&apos;s sandbox: use sandbox details, not your live account. No
        real money moves.
      </p>

      {saved && <p className="text-sm text-success-text mb-4">PayFast connected.</p>}
      {disconnected && <p className="text-sm text-success-text mb-4">PayFast disconnected. Orders are test orders again.</p>}

      <section className="border border-border rounded-lg bg-surface p-5 mb-8 max-w-xl">
        <h2 className="font-medium mb-1">Status</h2>
        {settings.connected ? (
          <div className="flex flex-col gap-3 text-sm">
            <p>
              Connected to PayFast (sandbox), merchant {settings.merchantId}
              {settings.usesTestMerchant && " (PayFast's public test merchant)"}
              {settings.hasPassphrase ? ", with a passphrase" : ", no passphrase"}.
            </p>
            <form action={disconnectPaymentsAction.bind(null, store)}>
              <button type="submit" className="text-sm text-ink-muted hover:text-accent underline">
                Disconnect PayFast
              </button>
            </form>
          </div>
        ) : (
          <p className="text-sm text-ink-muted">Not connected. Orders are placed as test orders.</p>
        )}
      </section>

      <section className="mb-10 max-w-xl">
        <h2 className="font-medium mb-1">Quickest: PayFast&apos;s test merchant</h2>
        <p className="text-sm text-ink-muted mb-3">
          No PayFast account needed. Payments go to PayFast&apos;s shared sandbox account, so you can try the whole
          checkout straight away.
        </p>
        <form action={connectTestMerchantAction.bind(null, store)}>
          <button type="submit" className="border border-border rounded-lg px-4 py-2 text-sm font-medium">
            Use PayFast&apos;s test merchant
          </button>
        </form>
      </section>

      <section className="max-w-xl">
        <h2 className="font-medium mb-1">Or connect your own PayFast sandbox account</h2>
        <p className="text-sm text-ink-muted mb-4">
          Sign up free at{" "}
          <a href="https://sandbox.payfast.co.za" target="_blank" rel="noopener noreferrer" className="underline">
            sandbox.payfast.co.za
          </a>
          , then copy the merchant ID and key from its dashboard. Saving replaces whatever is connected now.
        </p>
        <PayFastSettingsForm merchantId={settings.usesTestMerchant ? null : settings.merchantId} />
      </section>
    </main>
  );
}
