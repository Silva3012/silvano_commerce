import Link from "next/link";
import { logout } from "@/features/auth/actions";
import { requireAdmin } from "@/features/auth/session";
import { storePath } from "@/lib/store-path";

export default async function AdminPage({ params }: PageProps<"/s/[store]/admin">) {
  const { store } = await params;
  const admin = await requireAdmin(store);

  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <div className="flex items-center justify-between mb-6">
        <h1 className="font-display text-2xl font-medium">Admin</h1>
        <form action={logout.bind(null, store)}>
          <button type="submit" className="text-sm text-ink-muted hover:text-accent">
            Sign out ({admin.email})
          </button>
        </form>
      </div>

      <div className="flex gap-4 flex-wrap mb-6">
        <Link href={storePath(store, "/admin/products")} className="border border-border rounded-lg px-4 py-2 text-sm font-medium">
          Manage products
        </Link>
        <Link href={storePath(store, "/admin/categories")} className="border border-border rounded-lg px-4 py-2 text-sm font-medium">
          Manage categories
        </Link>
        <Link href={storePath(store, "/admin/videos")} className="border border-border rounded-lg px-4 py-2 text-sm font-medium">
          Manage videos
        </Link>
        <Link href={storePath(store, "/admin/drops")} className="border border-border rounded-lg px-4 py-2 text-sm font-medium">
          Drops
        </Link>
        <Link href={storePath(store, "/admin/inventory")} className="border border-border rounded-lg px-4 py-2 text-sm font-medium">
          Manage inventory
        </Link>
        <Link href={storePath(store, "/admin/orders")} className="border border-border rounded-lg px-4 py-2 text-sm font-medium">
          Manage orders
        </Link>
        <Link href={storePath(store, "/admin/customers")} className="border border-border rounded-lg px-4 py-2 text-sm font-medium">
          Customers
        </Link>
        <Link href={storePath(store, "/admin/ai")} className="border border-border rounded-lg px-4 py-2 text-sm font-medium">
          AI assistant
        </Link>
        {admin.role === "Owner" && (
          <>
            <Link href={storePath(store, "/admin/marketing")} className="border border-border rounded-lg px-4 py-2 text-sm font-medium">
              Emails
            </Link>
            <Link href={storePath(store, "/admin/settings")} className="border border-border rounded-lg px-4 py-2 text-sm font-medium">
              Store settings
            </Link>
            <Link href={storePath(store, "/admin/payments")} className="border border-border rounded-lg px-4 py-2 text-sm font-medium">
              Payments
            </Link>
            <Link href={storePath(store, "/admin/policies")} className="border border-border rounded-lg px-4 py-2 text-sm font-medium">
              Policies
            </Link>
            <Link href={storePath(store, "/admin/team")} className="border border-border rounded-lg px-4 py-2 text-sm font-medium">
              Team
            </Link>
          </>
        )}
      </div>
    </main>
  );
}
