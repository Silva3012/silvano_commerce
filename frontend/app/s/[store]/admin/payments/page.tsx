import { ReactNode } from "react";
import { BackLink } from "@/components/layout/BackLink";
import { requireOwner } from "@/features/auth/session";
import { getPaymentSettings } from "@/features/admin/payments-api";
import { disconnectGatewayAction } from "@/features/admin/payments-actions";
import { GatewayConnectForm } from "@/features/admin/GatewayConnectForm";
import { storePath } from "@/lib/store-path";
import { PaymentConnection } from "@/types/payments";

const external = "underline";

/** How to get each gateway's test details. A gateway without a guide here still gets its form. */
const guides: Record<string, ReactNode> = {
  PayFast: (
    <>
      <ol className="text-sm text-ink-muted mb-3 list-decimal pl-5 flex flex-col gap-1">
        <li>
          Sign up free at{" "}
          <a href="https://sandbox.payfast.co.za" target="_blank" rel="noopener noreferrer" className={external}>
            sandbox.payfast.co.za
          </a>
          .
        </li>
        <li>Under Settings there, set a Salt Passphrase.</li>
        <li>Copy the merchant ID and merchant key from its dashboard, and enter all three below.</li>
      </ol>
      <p className="text-sm text-ink-muted mb-4">
        The passphrase must match the one in your sandbox account exactly, or PayFast refuses the payment with a
        signature error.
      </p>
    </>
  ),
  Yoco: (
    <>
      <ol className="text-sm text-ink-muted mb-3 list-decimal pl-5 flex flex-col gap-1">
        <li>
          Sign up for Yoco at{" "}
          <a href="https://www.yoco.com" target="_blank" rel="noopener noreferrer" className={external}>
            yoco.com
          </a>{" "}
          (test keys are available straight after signing up).
        </li>
        <li>In the Yoco app or portal, find your API keys and copy the <strong>test</strong> secret key (it starts with sk_test_).</li>
        <li>Paste it below. We set up Yoco&apos;s payment confirmations for you.</li>
      </ol>
      <p className="text-sm text-ink-muted mb-4">Test payments use Yoco&apos;s test cards and never appear in your Yoco sales.</p>
    </>
  ),
};

function describe(connection: PaymentConnection): string {
  if (connection.provider === "PayFast") {
    const phrase = connection.secretsSet.includes("passphrase") ? ", with a passphrase" : ", no passphrase";
    return `Connected to PayFast (sandbox), merchant ${connection.settings.merchantId}${phrase}.`;
  }
  if (connection.provider === "Yoco") {
    return `Connected to Yoco (test keys), secret key ending ${connection.settings.keyEnding}.`;
  }
  return `Connected to ${connection.displayName}.`;
}

export default async function PaymentsPage({ params, searchParams }: PageProps<"/s/[store]/admin/payments">) {
  const { store } = await params;
  const session = await requireOwner(store);
  const [settings, query] = await Promise.all([getPaymentSettings(session), searchParams]);
  const connected = typeof query.connected === "string" ? query.connected : null;
  const disconnected = typeof query.disconnected === "string" ? query.disconnected : null;
  const nameOf = (provider: string) =>
    settings.gateways.find((g) => g.provider.toLowerCase() === provider.toLowerCase())?.displayName ?? provider;

  return (
    <main className="max-w-5xl mx-auto px-4 sm:px-8 py-12">
      <BackLink href={storePath(store, "/admin")} label="Admin" />
      <h1 className="font-display text-2xl font-medium mb-2">Payments</h1>
      <p className="text-sm text-ink-muted mb-4 max-w-xl">
        Connect your own account with any of the gateways below; you can connect more than one, and shoppers choose at
        checkout. They pay on the gateway&apos;s own page, and the money goes to your account, never through Silvano
        Commerce. Without a connected gateway, orders are placed as test orders with nothing to pay.
      </p>
      <p className="text-sm rounded-lg bg-warning-bg text-warning-text px-3 py-2 mb-6 max-w-xl">
        During the beta, payments only run in test mode (PayFast&apos;s sandbox, Yoco&apos;s test keys): use test
        details, not your live account. No real money moves.
      </p>

      {connected && <p className="text-sm text-success-text mb-4">{nameOf(connected)} connected.</p>}
      {disconnected && (
        <p className="text-sm text-success-text mb-4">
          {nameOf(disconnected)} disconnected.
          {settings.connected ? " Shoppers can still pay with your other gateways." : " Orders are test orders again."}
        </p>
      )}

      <div className="flex flex-col gap-6 max-w-xl">
        {settings.gateways.map((gateway) => {
          const connection = settings.connections.find((c) => c.provider === gateway.provider);
          return (
            <section
              key={gateway.provider}
              aria-labelledby={`gateway-${gateway.provider}`}
              className="border border-border rounded-lg bg-surface p-5"
            >
              <div className="flex items-center justify-between gap-3 mb-3">
                <h2 id={`gateway-${gateway.provider}`} className="font-medium">
                  {gateway.displayName}
                </h2>
                <span
                  className={`text-xs rounded-full px-2 py-0.5 ${connection ? "bg-success-bg text-success-text" : "bg-neutral-bg text-neutral-text"}`}
                >
                  {connection ? "Connected" : "Not connected"}
                </span>
              </div>

              {connection && (
                <div className="flex flex-col gap-3 text-sm mb-4">
                  <p>{describe(connection)}</p>
                  {connection.usesTestMerchant && (
                    <p role="alert" className="rounded-lg bg-warning-bg text-warning-text px-3 py-2" data-testid="shared-test-merchant">
                      This is PayFast&apos;s shared test account, which PayFast no longer accepts payments for: shoppers
                      see a signature error. Connect your own free sandbox account below.
                    </p>
                  )}
                  <form action={disconnectGatewayAction.bind(null, store, gateway.provider)}>
                    <button type="submit" className="text-sm text-ink-muted hover:text-accent underline">
                      Disconnect {gateway.displayName}
                    </button>
                  </form>
                </div>
              )}

              <details open={!connection || connection.usesTestMerchant} className="text-sm">
                <summary className="cursor-pointer font-medium mb-3">
                  {connection ? "Connect a different account" : `Connect your ${gateway.displayName} account`}
                </summary>
                {guides[gateway.provider]}
                <GatewayConnectForm
                  provider={gateway.provider}
                  displayName={gateway.displayName}
                  fields={gateway.fields}
                  initial={connection && !connection.usesTestMerchant ? connection.settings : {}}
                />
              </details>
            </section>
          );
        })}
      </div>
    </main>
  );
}
