import { displayPhone } from "@/lib/phone";
import Link from "next/link";
import { BackLink } from "@/components/layout/BackLink";
import { getAdminCustomers } from "@/features/admin/customers-api";
import { requireAdmin } from "@/features/auth/session";
import { storePath } from "@/lib/store-path";

function formatDate(value: string | null) {
  return value ? new Date(value).toLocaleDateString("en-ZA", { day: "numeric", month: "short", year: "numeric" }) : "—";
}

/**
 * Everyone who has bought from or registered with the store, guests included, for its owner and staff. Searchable,
 * and filterable to the customers who agreed to marketing; the owner can download that list.
 */
export default async function AdminCustomersPage({ params, searchParams }: PageProps<"/s/[store]/admin/customers">) {
  const { store } = await params;
  const admin = await requireAdmin(store);
  const { q, marketing } = await searchParams;
  const search = typeof q === "string" ? q.trim() : "";
  const marketingOnly = marketing === "1";
  const customers = await getAdminCustomers(admin, { search, marketingConsentOnly: marketingOnly });
  const filtered = Boolean(search) || marketingOnly;

  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href={storePath(store, "/admin")} label="Admin" />
      <div className="flex flex-wrap items-end justify-between gap-4 mb-2">
        <h1 className="font-display text-2xl font-medium">Customers</h1>
        {admin.role === "Owner" && (
          <a
            href={storePath(store, "/admin/customers/marketing-list")}
            className="border border-border rounded-lg px-4 py-2 text-sm font-medium hover:border-ink"
          >
            Download marketing list (CSV)
          </a>
        )}
      </div>
      <p className="text-sm text-ink-muted mb-6 max-w-2xl">
        Everyone who has ordered from your store or created an account, including guests. Only contact people for
        marketing if they&apos;ve agreed to it: the marketing list includes only them.
      </p>

      {/* Keyed on the filter: "Clear" is a client-side navigation, which would otherwise keep the old input values. */}
      <form key={`${search}|${marketingOnly}`} method="get" className="flex flex-wrap items-center gap-3 mb-6">
        <label className="sr-only" htmlFor="customer-search">
          Search customers
        </label>
        <input
          id="customer-search"
          name="q"
          type="search"
          defaultValue={search}
          placeholder="Search by name or email"
          className="flex-1 min-w-[220px] border border-border rounded-lg px-3 py-2 text-sm bg-surface"
        />
        <label className="flex items-center gap-2 text-sm">
          <input type="checkbox" name="marketing" value="1" defaultChecked={marketingOnly} />
          Agreed to marketing only
        </label>
        <button type="submit" className="border border-border rounded-lg px-4 py-2 text-sm font-medium">
          Filter
        </button>
        {filtered && (
          <Link href={storePath(store, "/admin/customers")} className="text-sm text-ink-muted underline">
            Clear
          </Link>
        )}
      </form>

      <p className="text-sm text-ink-muted mb-3">
        {customers.length} {customers.length === 1 ? "customer" : "customers"}
        {filtered ? " found" : ""}
      </p>

      <div className="border border-border rounded-lg bg-surface overflow-x-auto">
        {customers.length === 0 ? (
          <p className="p-4 text-sm text-ink-muted">{filtered ? "No customers match." : "No customers yet."}</p>
        ) : (
          <table className="w-full text-sm">
            <thead>
              <tr className="text-left text-ink-muted border-b border-border">
                <th className="font-medium p-3">Customer</th>
                <th className="font-medium p-3 text-right">Orders</th>
                <th className="font-medium p-3 text-right">Spent</th>
                <th className="font-medium p-3">Last order</th>
                <th className="font-medium p-3">Marketing</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-border">
              {customers.map((customer) => (
                <tr key={customer.id} data-testid="admin-customer">
                  <td className="p-3">
                    <Link href={storePath(store, `/admin/customers/${customer.id}`)} className="font-medium hover:underline">
                      {customer.name}
                    </Link>
                    <p className="text-ink-muted break-all">{customer.email}</p>
                    {customer.phone && <p className="text-ink-muted">{displayPhone(customer.phone)}</p>}
                    {customer.hasAccount && (
                      <span className="text-[11px] font-semibold px-2 py-0.5 rounded-full bg-neutral-bg text-neutral-text">Account</span>
                    )}
                  </td>
                  <td className="p-3 text-right">{customer.orderCount}</td>
                  <td className="p-3 text-right whitespace-nowrap">R{customer.totalSpent.toFixed(2)}</td>
                  <td className="p-3 whitespace-nowrap">{formatDate(customer.lastOrderAt)}</td>
                  <td className="p-3 whitespace-nowrap">
                    {customer.marketingConsentAt ? (
                      <span className="text-success-text">Yes, since {formatDate(customer.marketingConsentAt)}</span>
                    ) : (
                      <span className="text-ink-muted">No</span>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </div>
    </main>
  );
}
